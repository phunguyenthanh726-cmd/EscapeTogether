using System.Collections.Concurrent;
using System.Security.Cryptography;
using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Data;
using EscapeTogether.Server.Data.Entities;
using EscapeTogether.Server.Game;
using EscapeTogether.Server.Logging;
using EscapeTogether.Server.Rooms;
using EscapeTogether.Server.Security;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Networking;

/// <summary>
/// Central application-level request router and server-authoritative handler.
/// Enforces authentication, room membership, player roles, state transitions, and room isolation.
/// </summary>
public sealed class MessageRouter
{
    private readonly UserRepository _userRepository;
    private readonly MatchRepository _matchRepository;
    private readonly RoomManager _roomManager;
    private readonly ServerOptions _options;
    private readonly ServerLogger _logger;
    private readonly ConcurrentDictionary<int, string> _activeUserConnections = new();
    private readonly ConcurrentDictionary<string, PendingReconnectSession> _pendingReconnects = new();
    private readonly Func<GameRoom, Task> _startRoomTimerCallback;

    public MessageRouter(
        UserRepository userRepository,
        MatchRepository matchRepository,
        RoomManager roomManager,
        ServerOptions options,
        ServerLogger logger,
        Func<GameRoom, Task> startRoomTimerCallback)
    {
        _userRepository = userRepository;
        _matchRepository = matchRepository;
        _roomManager = roomManager;
        _options = options;
        _logger = logger;
        _startRoomTimerCallback = startRoomTimerCallback;
    }

    public async Task HandleMessageAsync(
        IClientConnection connection,
        MessageEnvelope envelope,
        CancellationToken cancellationToken)
    {
        if (!connection.RateLimiter.TryAcquire())
        {
            await SendErrorAsync(connection, "RATE_LIMITED", "Bạn gửi yêu cầu quá nhanh. Vui lòng thử lại sau giây lát.", envelope.RequestId, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        switch (envelope.Type)
        {
            case MessageTypes.Ping:
                await connection.SendAsync(MessageEnvelope.CreateEmpty(MessageTypes.Pong, envelope.RequestId), cancellationToken)
                    .ConfigureAwait(false);
                break;

            case MessageTypes.RegisterRequest:
                await HandleRegisterAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.LoginRequest:
                await HandleLoginAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.ResumeSessionRequest:
                await HandleResumeSessionAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.LogoutRequest:
                await HandleLogoutAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.GetMatchHistoryRequest:
                await HandleGetMatchHistoryAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.CreateRoomRequest:
                await HandleCreateRoomAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.JoinRoomRequest:
                await HandleJoinRoomAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.LeaveRoomRequest:
                await HandleLeaveRoomAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.SetReadyRequest:
                await HandleSetReadyAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.StartGameRequest:
                await HandleStartGameAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.ReturnToLobbyRequest:
                await HandleReturnToLobbyAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.SendChatRequest:
                await HandleSendChatAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.GetGameStateRequest:
                await HandleGetGameStateAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.InteractObjectRequest:
                await HandleInteractObjectAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.CollectItemRequest:
                await HandleCollectItemAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.InspectItemRequest:
                await HandleInspectItemAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.UseItemRequest:
                await HandleUseItemAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.SubmitPuzzleRequest:
                await HandleSubmitPuzzleAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            case MessageTypes.RequestHintRequest:
                await HandleRequestHintAsync(connection, envelope, cancellationToken).ConfigureAwait(false);
                break;

            default:
                await SendErrorAsync(connection, "UNKNOWN_MESSAGE", $"Loại thông điệp không được hỗ trợ: '{envelope.Type}'.", envelope.RequestId, cancellationToken)
                    .ConfigureAwait(false);
                break;
        }
    }

    public async Task HandleDisconnectAsync(IClientConnection connection)
    {
        int? userId = connection.UserId;
        string? username = connection.Username;
        string? sessionToken = connection.SessionToken;
        string? roomCode = connection.CurrentRoomCode;

        if (userId.HasValue)
        {
            _activeUserConnections.TryRemove(new KeyValuePair<int, string>(userId.Value, connection.ConnectionId));
        }

        if (!string.IsNullOrEmpty(roomCode) && userId.HasValue)
        {
            if (_options.DisconnectGraceSeconds > 0 &&
                !string.IsNullOrEmpty(sessionToken) &&
                await TryStartReconnectGraceAsync(roomCode, userId.Value, username ?? "Player", sessionToken).ConfigureAwait(false))
            {
                connection.ClearAuthentication();
                return;
            }

            await RemovePlayerFromRoomAsync(connection, roomCode, userId.Value, username ?? "Player", isDisconnect: true)
                .ConfigureAwait(false);
        }

        connection.ClearAuthentication();
    }

    private async Task<bool> TryStartReconnectGraceAsync(string roomCode, int userId, string username, string sessionToken)
    {
        GameRoom? room = _roomManager.GetRoom(roomCode);
        if (room is null)
        {
            return false;
        }

        int graceSeconds = _options.DisconnectGraceSeconds;
        List<IClientConnection> partnerPeers = [];
        CancellationTokenSource? graceCts = null;

        lock (room.SyncRoot)
        {
            if (room.State != RoomState.Playing || room.Engine is null)
            {
                return false;
            }

            RoomPlayer? player = room.FindPlayer(userId);
            if (player is null)
            {
                return false;
            }

            player.IsConnected = false;
            graceCts = new CancellationTokenSource();
            partnerPeers = GetConnectedPeersLocked(room);
        }

        var pending = new PendingReconnectSession(userId, username, roomCode, sessionToken, graceCts);
        _pendingReconnects[sessionToken] = pending;

        _logger.Warn("RECONNECT", $"User '{username}' disconnected during match in room {roomCode}. Holding slot for {graceSeconds}s.");

        if (partnerPeers.Count > 0)
        {
            var discEvent = new PlayerDisconnectedEvent
            {
                RoomCode = roomCode,
                Username = username,
                Message = $"{username} tạm mất kết nối! Đang chờ kết nối lại trong {graceSeconds} giây...",
                MatchAborted = false,
                ReconnectGraceSeconds = graceSeconds
            };
            MessageEnvelope discMsg = MessageEnvelope.Create(MessageTypes.PlayerDisconnected, discEvent);
            foreach (IClientConnection peer in partnerPeers)
            {
                await peer.SendAsync(discMsg).ConfigureAwait(false);
            }

            await BroadcastSystemChatAsync(partnerPeers, discEvent.Message, CancellationToken.None).ConfigureAwait(false);
            await BroadcastRoleGameSnapshotsAsync(room, CancellationToken.None).ConfigureAwait(false);
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(graceSeconds), graceCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                graceCts.Dispose();
            }

            if (_pendingReconnects.TryRemove(sessionToken, out _))
            {
                _logger.Warn("RECONNECT", $"Reconnect grace expired for '{username}' in room {roomCode}. Aborting match safely.");
                await RemovePlayerFromRoomAsync(null, roomCode, userId, username, isDisconnect: true).ConfigureAwait(false);
            }
        });

        return true;
    }

    public async Task HandleRoomTimeoutAsync(GameRoom room)
    {
        GameEndedEvent? endedEvent = null;
        List<(IClientConnection Conn, PlayerRole Role, bool PartnerConnected)> recipients = [];
        MatchPersistencePayload? matchToSave = null;

        lock (room.SyncRoot)
        {
            if (room.Engine is null || !room.Engine.TryExpireByTimeout())
            {
                return;
            }

            room.State = RoomState.Lost;
            room.CancelTimer();

            if (!room.MatchResultPersisted)
            {
                room.MatchResultPersisted = true;
                matchToSave = BuildMatchPersistencePayload(room, MatchResult.Lost);
            }

            endedEvent = BuildGameEndedEvent(room, MatchResult.Lost,
                "Hết thời gian 30 phút! Nguồn điện dự phòng đã tắt hoàn toàn và cửa thoát hiểm bị niêm phong.");

            foreach (RoomPlayer player in room.Players.Where(p => p.IsConnected))
            {
                bool partnerConn = room.Players.Any(other => other.UserId != player.UserId && other.IsConnected);
                recipients.Add((player.Connection, player.Role, partnerConn));
            }
        }

        if (matchToSave is not null)
        {
            await PersistMatchSafelyAsync(matchToSave).ConfigureAwait(false);
        }

        if (endedEvent is not null)
        {
            MessageEnvelope endMsg = MessageEnvelope.Create(MessageTypes.GameEnded, endedEvent);
            foreach ((IClientConnection conn, PlayerRole role, bool partnerConn) in recipients)
            {
                await conn.SendAsync(endMsg).ConfigureAwait(false);
                await SendRoleSnapshotAsync(room, conn, role, partnerConn).ConfigureAwait(false);
            }

            _logger.Info("GAME", $"Room {room.RoomCode} ended with LOST (timeout).");
        }
    }

    // ==================== AUTH & HISTORY ====================

    private async Task HandleRegisterAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        RegisterRequest? req = envelope.DeserializePayload<RegisterRequest>();
        if (req is null)
        {
            await SendResponseAsync(conn, MessageTypes.RegisterResponse,
                new RegisterResponse { Success = false, Message = "Dữ liệu đăng ký không hợp lệ." }, envelope.RequestId, ct);
            return;
        }

        (bool validUser, string userErr) = InputValidator.ValidateUsername(req.Username);
        if (!validUser)
        {
            await SendResponseAsync(conn, MessageTypes.RegisterResponse,
                new RegisterResponse { Success = false, Message = userErr }, envelope.RequestId, ct);
            return;
        }

        (bool validPass, string passErr) = InputValidator.ValidatePassword(req.Password);
        if (!validPass)
        {
            await SendResponseAsync(conn, MessageTypes.RegisterResponse,
                new RegisterResponse { Success = false, Message = passErr }, envelope.RequestId, ct);
            return;
        }

        string hash = PasswordHasher.HashPassword(req.Password);
        (bool created, UserEntity? user, string err) = await _userRepository.CreateUserAsync(req.Username, hash, ct).ConfigureAwait(false);

        if (!created || user is null)
        {
            await SendResponseAsync(conn, MessageTypes.RegisterResponse,
                new RegisterResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        _logger.Success("AUTH", $"Registered new user '{user.Username}' (Id={user.Id}).");
        await SendResponseAsync(conn, MessageTypes.RegisterResponse,
            new RegisterResponse
            {
                Success = true,
                Message = "Đăng ký tài khoản thành công! Bạn có thể đăng nhập ngay bây giờ.",
                UserId = user.Id,
                Username = user.Username
            }, envelope.RequestId, ct);
    }

    private async Task HandleLoginAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (conn.IsAuthenticated)
        {
            await SendResponseAsync(conn, MessageTypes.LoginResponse,
                new LoginResponse { Success = false, Message = "Kết nối này đã đăng nhập rồi." }, envelope.RequestId, ct);
            return;
        }

        LoginRequest? req = envelope.DeserializePayload<LoginRequest>();
        if (req is null || string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrEmpty(req.Password))
        {
            await SendResponseAsync(conn, MessageTypes.LoginResponse,
                new LoginResponse { Success = false, Message = "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu." }, envelope.RequestId, ct);
            return;
        }

        UserEntity? user = await _userRepository.GetByUsernameAsync(req.Username, ct).ConfigureAwait(false);
        if (user is null || !PasswordHasher.VerifyPassword(req.Password, user.PasswordHash))
        {
            await SendResponseAsync(conn, MessageTypes.LoginResponse,
                new LoginResponse { Success = false, Message = "Tên đăng nhập hoặc mật khẩu không đúng." }, envelope.RequestId, ct);
            return;
        }

        if (!_activeUserConnections.TryAdd(user.Id, conn.ConnectionId))
        {
            await SendResponseAsync(conn, MessageTypes.LoginResponse,
                new LoginResponse { Success = false, Message = "Tài khoản này đang đăng nhập ở một phiên khác." }, envelope.RequestId, ct);
            return;
        }

        string sessionToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        conn.SetAuthenticated(user.Id, user.Username, sessionToken);
        _logger.Info("AUTH", $"User '{user.Username}' logged in from {conn.RemoteEndPoint}.");

        await SendResponseAsync(conn, MessageTypes.LoginResponse,
            new LoginResponse
            {
                Success = true,
                Message = "Đăng nhập thành công.",
                UserId = user.Id,
                Username = user.Username,
                SessionToken = sessionToken
            }, envelope.RequestId, ct);
    }

    private async Task HandleResumeSessionAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (conn.IsAuthenticated)
        {
            await SendResponseAsync(conn, MessageTypes.ResumeSessionResponse,
                new ResumeSessionResponse { Success = false, Message = "Kết nối này đã được xác thực." }, envelope.RequestId, ct);
            return;
        }

        ResumeSessionRequest? req = envelope.DeserializePayload<ResumeSessionRequest>();
        if (req is null || string.IsNullOrWhiteSpace(req.SessionToken))
        {
            await SendResponseAsync(conn, MessageTypes.ResumeSessionResponse,
                new ResumeSessionResponse { Success = false, Message = "Thiếu mã phiên kết nối lại." }, envelope.RequestId, ct);
            return;
        }

        if (!_pendingReconnects.TryRemove(req.SessionToken.Trim(), out PendingReconnectSession? pending))
        {
            await SendResponseAsync(conn, MessageTypes.ResumeSessionResponse,
                new ResumeSessionResponse { Success = false, Message = "Phiên kết nối lại không tồn tại hoặc đã hết hạn." }, envelope.RequestId, ct);
            return;
        }

        try { pending.GraceCts.Cancel(); } catch { }

        GameRoom? room = _roomManager.GetRoom(pending.RoomCode);
        if (room is null)
        {
            await SendResponseAsync(conn, MessageTypes.ResumeSessionResponse,
                new ResumeSessionResponse { Success = false, Message = "Phòng chơi không còn tồn tại." }, envelope.RequestId, ct);
            return;
        }

        if (!_activeUserConnections.TryAdd(pending.UserId, conn.ConnectionId))
        {
            await SendResponseAsync(conn, MessageTypes.ResumeSessionResponse,
                new ResumeSessionResponse { Success = false, Message = "Tài khoản này đang hoạt động ở phiên khác." }, envelope.RequestId, ct);
            return;
        }

        RoomSnapshotDto? roomSnap = null;
        GameStateSnapshotDto? gameSnap = null;
        List<IClientConnection> peers = [];
        bool attached = false;

        lock (room.SyncRoot)
        {
            RoomPlayer? player = room.FindPlayer(pending.UserId);
            if (player is not null && room.Engine is not null && room.State == RoomState.Playing)
            {
                player.Connection = conn;
                player.IsConnected = true;
                conn.SetAuthenticated(pending.UserId, pending.Username, pending.SessionToken);
                conn.CurrentRoomCode = room.RoomCode;

                bool partnerConn = room.Players.Any(p => p.UserId != pending.UserId && p.IsConnected);
                roomSnap = room.BuildLobbySnapshot();
                gameSnap = room.Engine.BuildSnapshotFor(player.Role, partnerConn);
                peers = GetConnectedPeersLocked(room);
                attached = true;
            }
        }

        if (!attached)
        {
            _activeUserConnections.TryRemove(new KeyValuePair<int, string>(pending.UserId, conn.ConnectionId));
            await SendResponseAsync(conn, MessageTypes.ResumeSessionResponse,
                new ResumeSessionResponse { Success = false, Message = "Trận đấu đã kết thúc trước khi kết nối lại." }, envelope.RequestId, ct);
            return;
        }

        _logger.Success("RECONNECT", $"User '{pending.Username}' resumed match in room {room.RoomCode}.");
        await SendResponseAsync(conn, MessageTypes.ResumeSessionResponse, new ResumeSessionResponse
        {
            Success = true,
            Message = "Đã khôi phục phiên chơi thành công!",
            UserId = pending.UserId,
            Username = pending.Username,
            Room = roomSnap,
            GameState = gameSnap
        }, envelope.RequestId, ct);

        await BroadcastNotificationAsync(peers, "Success", $"{pending.Username} đã kết nối lại phòng {room.RoomCode}!", ct).ConfigureAwait(false);
        await BroadcastSystemChatAsync(peers, $"{pending.Username} đã kết nối lại thành công!", ct).ConfigureAwait(false);
        await BroadcastRoleGameSnapshotsAsync(room, ct).ConfigureAwait(false);
    }

    private async Task HandleLogoutAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!conn.IsAuthenticated || conn.UserId is null)
        {
            await SendResponseAsync(conn, MessageTypes.LogoutResponse,
                new LogoutResponse { Success = false, Message = "Bạn chưa đăng nhập." }, envelope.RequestId, ct);
            return;
        }

        int userId = conn.UserId.Value;
        string username = conn.Username ?? "Player";
        string? roomCode = conn.CurrentRoomCode;

        if (!string.IsNullOrEmpty(roomCode))
        {
            await RemovePlayerFromRoomAsync(conn, roomCode, userId, username, isDisconnect: false).ConfigureAwait(false);
        }

        _activeUserConnections.TryRemove(new KeyValuePair<int, string>(userId, conn.ConnectionId));
        conn.ClearAuthentication();

        _logger.Info("AUTH", $"User '{username}' logged out.");
        await SendResponseAsync(conn, MessageTypes.LogoutResponse,
            new LogoutResponse { Success = true, Message = "Đã đăng xuất." }, envelope.RequestId, ct);
    }

    private async Task HandleGetMatchHistoryAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!await EnsureAuthenticatedAsync(conn, envelope.RequestId, ct).ConfigureAwait(false))
        {
            return;
        }

        GetMatchHistoryRequest? req = envelope.DeserializePayload<GetMatchHistoryRequest>();
        int limit = req?.Limit ?? 30;

        List<MatchHistoryEntryDto> history = await _matchRepository
            .GetHistoryForUserAsync(conn.UserId!.Value, limit, ct)
            .ConfigureAwait(false);

        await SendResponseAsync(conn, MessageTypes.GetMatchHistoryResponse,
            new GetMatchHistoryResponse
            {
                Success = true,
                Message = "OK",
                Matches = history
            }, envelope.RequestId, ct);
    }

    // ==================== LOBBY & CHAT ====================

    private async Task HandleCreateRoomAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!await EnsureAuthenticatedAsync(conn, envelope.RequestId, ct).ConfigureAwait(false))
        {
            return;
        }

        (bool success, GameRoom? room, string err) = _roomManager.CreateRoom(conn);
        if (!success || room is null)
        {
            await SendResponseAsync(conn, MessageTypes.CreateRoomResponse,
                new CreateRoomResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        RoomSnapshotDto snapshot;
        lock (room.SyncRoot)
        {
            snapshot = room.BuildLobbySnapshot();
        }

        _logger.Info("LOBBY", $"User '{conn.Username}' created room {room.RoomCode}.");
        await SendResponseAsync(conn, MessageTypes.CreateRoomResponse,
            new CreateRoomResponse { Success = true, Message = "Tạo phòng thành công.", Room = snapshot }, envelope.RequestId, ct);
    }

    private async Task HandleJoinRoomAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!await EnsureAuthenticatedAsync(conn, envelope.RequestId, ct).ConfigureAwait(false))
        {
            return;
        }

        JoinRoomRequest? req = envelope.DeserializePayload<JoinRoomRequest>();
        (bool validCode, string normalizedCode, string codeErr) = InputValidator.ValidateRoomCode(req?.RoomCode);
        if (!validCode)
        {
            await SendResponseAsync(conn, MessageTypes.JoinRoomResponse,
                new JoinRoomResponse { Success = false, Message = codeErr }, envelope.RequestId, ct);
            return;
        }

        (bool success, GameRoom? room, string err) = _roomManager.JoinRoom(conn, normalizedCode);
        if (!success || room is null)
        {
            await SendResponseAsync(conn, MessageTypes.JoinRoomResponse,
                new JoinRoomResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        RoomSnapshotDto snapshot;
        List<IClientConnection> peers;
        lock (room.SyncRoot)
        {
            snapshot = room.BuildLobbySnapshot();
            peers = GetConnectedPeersLocked(room);
        }

        _logger.Info("LOBBY", $"User '{conn.Username}' joined room {room.RoomCode}.");
        await SendResponseAsync(conn, MessageTypes.JoinRoomResponse,
            new JoinRoomResponse { Success = true, Message = "Tham gia phòng thành công.", Room = snapshot }, envelope.RequestId, ct);

        await BroadcastRoomSnapshotAsync(peers, snapshot, ct).ConfigureAwait(false);
        await BroadcastSystemChatAsync(peers, $"{conn.Username} đã tham gia phòng {room.RoomCode}.", ct).ConfigureAwait(false);
    }

    private async Task HandleLeaveRoomAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!await EnsureAuthenticatedAsync(conn, envelope.RequestId, ct).ConfigureAwait(false))
        {
            return;
        }

        string? roomCode = conn.CurrentRoomCode;
        if (string.IsNullOrEmpty(roomCode))
        {
            await SendResponseAsync(conn, MessageTypes.LeaveRoomResponse,
                new LeaveRoomResponse { Success = false, Message = "Bạn không ở trong phòng nào." }, envelope.RequestId, ct);
            return;
        }

        await RemovePlayerFromRoomAsync(conn, roomCode, conn.UserId!.Value, conn.Username!, isDisconnect: false).ConfigureAwait(false);
        await SendResponseAsync(conn, MessageTypes.LeaveRoomResponse,
            new LeaveRoomResponse { Success = true, Message = "Đã rời khỏi phòng." }, envelope.RequestId, ct);
    }

    private async Task HandleSetReadyAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!await EnsureAuthenticatedAsync(conn, envelope.RequestId, ct).ConfigureAwait(false))
        {
            return;
        }

        GameRoom? room = _roomManager.GetRoom(conn.CurrentRoomCode);
        if (room is null)
        {
            await SendResponseAsync(conn, MessageTypes.SetReadyResponse,
                new SetReadyResponse { Success = false, Message = "Bạn không ở trong phòng chờ nào." }, envelope.RequestId, ct);
            return;
        }

        SetReadyRequest? req = envelope.DeserializePayload<SetReadyRequest>();
        bool desiredReady = req?.IsReady ?? false;

        RoomSnapshotDto? snapshot = null;
        List<IClientConnection> peers = [];
        string? errorMsg = null;

        lock (room.SyncRoot)
        {
            if (room.State != RoomState.Waiting && room.State != RoomState.Ready)
            {
                errorMsg = "Không thể đổi trạng thái sẵn sàng lúc này.";
            }
            else
            {
                RoomPlayer? player = room.FindPlayer(conn.UserId!.Value);
                if (player is null)
                {
                    errorMsg = "Không tìm thấy bạn trong phòng.";
                }
                else
                {
                    player.IsReady = desiredReady;
                    room.RefreshLobbyReadyState();
                    snapshot = room.BuildLobbySnapshot();
                    peers = GetConnectedPeersLocked(room);
                }
            }
        }

        if (errorMsg is not null || snapshot is null)
        {
            await SendResponseAsync(conn, MessageTypes.SetReadyResponse,
                new SetReadyResponse { Success = false, Message = errorMsg ?? "Không thể cập nhật trạng thái." }, envelope.RequestId, ct);
            return;
        }

        await SendResponseAsync(conn, MessageTypes.SetReadyResponse,
            new SetReadyResponse { Success = true, Message = desiredReady ? "Đã sẵn sàng." : "Đã hủy sẵn sàng.", Room = snapshot }, envelope.RequestId, ct);
        await BroadcastRoomSnapshotAsync(peers, snapshot, ct).ConfigureAwait(false);
    }

    private async Task HandleStartGameAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!await EnsureAuthenticatedAsync(conn, envelope.RequestId, ct).ConfigureAwait(false))
        {
            return;
        }

        GameRoom? room = _roomManager.GetRoom(conn.CurrentRoomCode);
        if (room is null)
        {
            await SendResponseAsync(conn, MessageTypes.StartGameResponse,
                new StartGameResponse { Success = false, Message = "Bạn không ở trong phòng nào." }, envelope.RequestId, ct);
            return;
        }

        string? failureReason = null;
        List<(IClientConnection Conn, GameStateSnapshotDto Snapshot)> initialSnapshots = [];
        List<IClientConnection> peers = [];
        RoomSnapshotDto? roomSnapshot = null;

        lock (room.SyncRoot)
        {
            if (room.OwnerUserId != conn.UserId!.Value)
            {
                failureReason = "Chỉ chủ phòng mới có quyền bắt đầu trò chơi.";
            }
            else if (room.State == RoomState.Playing)
            {
                failureReason = "Trò chơi đã đang diễn ra.";
            }
            else if (room.Players.Count != ProtocolConstants.MaxPlayersPerRoom)
            {
                failureReason = "Cần đủ đúng 2 người chơi trong phòng mới có thể bắt đầu.";
            }
            else if (!room.Players.All(p => p.IsConnected && p.IsReady))
            {
                failureReason = "Cả 2 người chơi phải nhấn 'Sẵn sàng' trước khi bắt đầu.";
            }
            else
            {
                // Server-authoritative role assignment: Room owner = Scientist, Partner = Operator
                RoomPlayer scientist = room.Players.First(p => p.UserId == room.OwnerUserId);
                RoomPlayer op = room.Players.First(p => p.UserId != room.OwnerUserId);

                scientist.Role = PlayerRole.Scientist;
                op.Role = PlayerRole.Operator;

                room.Engine = new GameSessionEngine(
                    room.RoomCode,
                    scientist.UserId,
                    scientist.Username,
                    op.UserId,
                    op.Username,
                    _options.GameDurationSeconds);

                room.State = RoomState.Playing;
                room.MatchResultPersisted = false;
                roomSnapshot = room.BuildLobbySnapshot();
                peers = GetConnectedPeersLocked(room);

                initialSnapshots.Add((scientist.Connection, room.Engine.BuildSnapshotFor(PlayerRole.Scientist, op.IsConnected)));
                initialSnapshots.Add((op.Connection, room.Engine.BuildSnapshotFor(PlayerRole.Operator, scientist.IsConnected)));
            }
        }

        if (failureReason is not null)
        {
            await SendResponseAsync(conn, MessageTypes.StartGameResponse,
                new StartGameResponse { Success = false, Message = failureReason }, envelope.RequestId, ct);
            return;
        }

        _logger.Success("GAME", $"Started match in room {room.RoomCode} (duration={_options.GameDurationSeconds}s).");
        await SendResponseAsync(conn, MessageTypes.StartGameResponse,
            new StartGameResponse { Success = true, Message = "Trò chơi bắt đầu!" }, envelope.RequestId, ct);

        if (roomSnapshot is not null)
        {
            await BroadcastRoomSnapshotAsync(peers, roomSnapshot, ct).ConfigureAwait(false);
        }

        // Send role-filtered GameStarted payload to each player (strict clue & object isolation).
        foreach ((IClientConnection targetConn, GameStateSnapshotDto snapshot) in initialSnapshots)
        {
            await targetConn.SendAsync(MessageEnvelope.Create(MessageTypes.GameStarted, snapshot), ct).ConfigureAwait(false);
        }

        await BroadcastSystemChatAsync(peers,
            "BÁO ĐỘNG KHẨN CẤP: Cửa phòng thí nghiệm đã phong tỏa! Nguồn điện dự phòng chỉ còn 30 phút. Hãy trao đổi manh mối để thoát ra!", ct)
            .ConfigureAwait(false);

        await _startRoomTimerCallback(room).ConfigureAwait(false);
    }

    private async Task HandleReturnToLobbyAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!await EnsureAuthenticatedAsync(conn, envelope.RequestId, ct).ConfigureAwait(false))
        {
            return;
        }

        GameRoom? room = _roomManager.GetRoom(conn.CurrentRoomCode);
        if (room is null)
        {
            await SendResponseAsync(conn, MessageTypes.ReturnToLobbyResponse,
                new ReturnToLobbyResponse { Success = false, Message = "Bạn không ở trong phòng nào." }, envelope.RequestId, ct);
            return;
        }

        RoomSnapshotDto? snapshot = null;
        List<IClientConnection> peers = [];
        string? errorMsg = null;

        lock (room.SyncRoot)
        {
            if (room.State == RoomState.Playing)
            {
                errorMsg = "Trận đấu đang diễn ra, không thể quay về sảnh.";
            }
            else
            {
                room.CancelTimer();
                room.Engine = null;
                room.MatchResultPersisted = false;
                room.State = RoomState.Waiting;
                foreach (RoomPlayer player in room.Players)
                {
                    player.IsReady = false;
                    player.Role = PlayerRole.None;
                }

                snapshot = room.BuildLobbySnapshot();
                peers = GetConnectedPeersLocked(room);
            }
        }

        if (errorMsg is not null || snapshot is null)
        {
            await SendResponseAsync(conn, MessageTypes.ReturnToLobbyResponse,
                new ReturnToLobbyResponse { Success = false, Message = errorMsg ?? "Không thể quay về phòng chờ." }, envelope.RequestId, ct);
            return;
        }

        await SendResponseAsync(conn, MessageTypes.ReturnToLobbyResponse,
            new ReturnToLobbyResponse { Success = true, Message = "Đã quay về phòng chờ.", Room = snapshot }, envelope.RequestId, ct);
        await BroadcastRoomSnapshotAsync(peers, snapshot, ct).ConfigureAwait(false);
    }

    private async Task HandleSendChatAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!await EnsureAuthenticatedAsync(conn, envelope.RequestId, ct).ConfigureAwait(false))
        {
            return;
        }

        GameRoom? room = _roomManager.GetRoom(conn.CurrentRoomCode);
        if (room is null)
        {
            await SendResponseAsync(conn, MessageTypes.SendChatResponse,
                new SendChatResponse { Success = false, Message = "Bạn phải ở trong một phòng để trò chuyện." }, envelope.RequestId, ct);
            return;
        }

        SendChatRequest? req = envelope.DeserializePayload<SendChatRequest>();
        (bool valid, string sanitized, string err) = InputValidator.ValidateChatMessage(req?.Text);
        if (!valid)
        {
            await SendResponseAsync(conn, MessageTypes.SendChatResponse,
                new SendChatResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        ChatMessageDto? chatEvent = null;
        List<IClientConnection> peers = [];
        string? errorMsg = null;

        lock (room.SyncRoot)
        {
            RoomPlayer? sender = room.FindPlayer(conn.UserId!.Value);
            if (sender is null)
            {
                errorMsg = "Bạn không thuộc phòng này.";
            }
            else
            {
                chatEvent = new ChatMessageDto
                {
                    SenderUsername = sender.Username,
                    SenderRole = sender.Role,
                    IsSystem = false,
                    Text = sanitized,
                    TimestampUtc = DateTime.UtcNow
                };
                peers = GetConnectedPeersLocked(room);
            }
        }

        if (errorMsg is not null || chatEvent is null)
        {
            await SendResponseAsync(conn, MessageTypes.SendChatResponse,
                new SendChatResponse { Success = false, Message = errorMsg ?? "Không thể gửi tin nhắn." }, envelope.RequestId, ct);
            return;
        }

        await SendResponseAsync(conn, MessageTypes.SendChatResponse,
            new SendChatResponse { Success = true, Message = "OK" }, envelope.RequestId, ct);

        MessageEnvelope broadcast = MessageEnvelope.Create(MessageTypes.ChatMessageReceived, chatEvent);
        foreach (IClientConnection peer in peers)
        {
            await peer.SendAsync(broadcast, ct).ConfigureAwait(false);
        }
    }

    // ==================== GAMEPLAY ====================

    private async Task HandleGetGameStateAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!TryGetActiveGameContext(conn, out GameRoom? room, out RoomPlayer? player, out string err))
        {
            await SendResponseAsync(conn, MessageTypes.GetGameStateResponse,
                new GetGameStateResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        GameStateSnapshotDto snapshot;
        lock (room!.SyncRoot)
        {
            bool partnerConnected = room.Players.Any(p => p.UserId != player!.UserId && p.IsConnected);
            snapshot = room.Engine!.BuildSnapshotFor(player!.Role, partnerConnected);
        }

        await SendResponseAsync(conn, MessageTypes.GetGameStateResponse,
            new GetGameStateResponse { Success = true, Message = "OK", GameState = snapshot }, envelope.RequestId, ct);
    }

    private async Task HandleInteractObjectAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!TryGetActiveGameContext(conn, out GameRoom? room, out RoomPlayer? player, out string err))
        {
            await SendResponseAsync(conn, MessageTypes.InteractObjectResponse,
                new InteractObjectResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        InteractObjectRequest? req = envelope.DeserializePayload<InteractObjectRequest>();
        if (req is null || string.IsNullOrWhiteSpace(req.ObjectId))
        {
            await SendResponseAsync(conn, MessageTypes.InteractObjectResponse,
                new InteractObjectResponse { Success = false, Message = "Thiếu mã đối tượng." }, envelope.RequestId, ct);
            return;
        }

        InteractObjectResponse res;
        lock (room!.SyncRoot)
        {
            res = room.Engine!.InteractObject(player!.Role, req.ObjectId.Trim());
        }

        await SendResponseAsync(conn, MessageTypes.InteractObjectResponse, res, envelope.RequestId, ct);
    }

    private async Task HandleCollectItemAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!TryGetActiveGameContext(conn, out GameRoom? room, out RoomPlayer? player, out string err))
        {
            await SendResponseAsync(conn, MessageTypes.CollectItemResponse,
                new CollectItemResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        CollectItemRequest? req = envelope.DeserializePayload<CollectItemRequest>();
        if (req is null || string.IsNullOrWhiteSpace(req.ObjectId))
        {
            await SendResponseAsync(conn, MessageTypes.CollectItemResponse,
                new CollectItemResponse { Success = false, Message = "Thiếu mã đối tượng." }, envelope.RequestId, ct);
            return;
        }

        CollectItemResponse res;
        lock (room!.SyncRoot)
        {
            res = room.Engine!.CollectItem(player!.Role, req.ObjectId.Trim());
        }

        await SendResponseAsync(conn, MessageTypes.CollectItemResponse, res, envelope.RequestId, ct);
        if (res.Success)
        {
            await BroadcastRoleGameSnapshotsAsync(room!, ct).ConfigureAwait(false);
        }
    }

    private async Task HandleInspectItemAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!TryGetActiveGameContext(conn, out GameRoom? room, out RoomPlayer? player, out string err))
        {
            await SendResponseAsync(conn, MessageTypes.InspectItemResponse,
                new InspectItemResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        InspectItemRequest? req = envelope.DeserializePayload<InspectItemRequest>();
        if (req is null || string.IsNullOrWhiteSpace(req.ItemId))
        {
            await SendResponseAsync(conn, MessageTypes.InspectItemResponse,
                new InspectItemResponse { Success = false, Message = "Thiếu mã vật phẩm." }, envelope.RequestId, ct);
            return;
        }

        InspectItemResponse res;
        lock (room!.SyncRoot)
        {
            res = room.Engine!.InspectItem(player!.Role, req.ItemId.Trim());
        }

        await SendResponseAsync(conn, MessageTypes.InspectItemResponse, res, envelope.RequestId, ct);
    }

    private async Task HandleUseItemAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!TryGetActiveGameContext(conn, out GameRoom? room, out RoomPlayer? player, out string err))
        {
            await SendResponseAsync(conn, MessageTypes.UseItemResponse,
                new UseItemResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        UseItemRequest? req = envelope.DeserializePayload<UseItemRequest>();
        if (req is null || string.IsNullOrWhiteSpace(req.ItemId) || string.IsNullOrWhiteSpace(req.TargetObjectId))
        {
            await SendResponseAsync(conn, MessageTypes.UseItemResponse,
                new UseItemResponse { Success = false, Message = "Thiếu thông tin vật phẩm hoặc đối tượng mục tiêu." }, envelope.RequestId, ct);
            return;
        }

        ItemUseOutcome outcome;
        List<IClientConnection> peers;
        lock (room!.SyncRoot)
        {
            outcome = room.Engine!.UseItem(player!.Role, req.ItemId.Trim(), req.TargetObjectId.Trim());
            peers = GetConnectedPeersLocked(room);
        }

        await SendResponseAsync(conn, MessageTypes.UseItemResponse, new UseItemResponse
        {
            Success = outcome.Success,
            Message = outcome.Message,
            ItemConsumed = outcome.ItemConsumed,
            RevealedClue = outcome.RevealedClue
        }, envelope.RequestId, ct);

        if (outcome.Success)
        {
            await BroadcastRoleGameSnapshotsAsync(room!, ct).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(outcome.CrossRoomNotification))
            {
                await BroadcastNotificationAsync(peers, "Info", outcome.CrossRoomNotification, ct).ConfigureAwait(false);
                await BroadcastSystemChatAsync(peers, outcome.CrossRoomNotification, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task HandleSubmitPuzzleAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!TryGetActiveGameContext(conn, out GameRoom? room, out RoomPlayer? player, out string err))
        {
            await SendResponseAsync(conn, MessageTypes.SubmitPuzzleResponse,
                new SubmitPuzzleResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        SubmitPuzzleRequest? req = envelope.DeserializePayload<SubmitPuzzleRequest>();
        if (req is null || string.IsNullOrWhiteSpace(req.PuzzleId))
        {
            await SendResponseAsync(conn, MessageTypes.SubmitPuzzleResponse,
                new SubmitPuzzleResponse { Success = false, Message = "Thiếu mã câu đố." }, envelope.RequestId, ct);
            return;
        }

        (bool validAns, string normalizedAns, string ansErr) = InputValidator.ValidatePuzzleAnswer(req.Answer);
        if (!validAns)
        {
            await SendResponseAsync(conn, MessageTypes.SubmitPuzzleResponse,
                new SubmitPuzzleResponse { Success = false, PuzzleId = req.PuzzleId, Message = ansErr }, envelope.RequestId, ct);
            return;
        }

        PuzzleSubmissionOutcome outcome;
        List<IClientConnection> peers;
        GameEndedEvent? endedEvent = null;
        MatchPersistencePayload? matchToSave = null;

        lock (room!.SyncRoot)
        {
            outcome = room.Engine!.SubmitPuzzle(player!.Role, player.Username, req.PuzzleId.Trim(), normalizedAns);
            peers = GetConnectedPeersLocked(room);

            if (outcome.MatchWon)
            {
                room.State = RoomState.Won;
                room.CancelTimer();

                if (!room.MatchResultPersisted)
                {
                    room.MatchResultPersisted = true;
                    matchToSave = BuildMatchPersistencePayload(room, MatchResult.Won);
                }

                endedEvent = BuildGameEndedEvent(room, MatchResult.Won,
                    "Chúc mừng! Cả hai bạn đã giải mã thành công tất cả 7 thử thách và thoát khỏi The Forgotten Lab!");
            }
        }

        await SendResponseAsync(conn, MessageTypes.SubmitPuzzleResponse, new SubmitPuzzleResponse
        {
            Success = outcome.Success,
            IsCorrect = outcome.IsCorrect,
            PuzzleCompleted = outcome.PuzzleCompleted,
            PuzzleId = req.PuzzleId.Trim(),
            Message = outcome.Message
        }, envelope.RequestId, ct);

        if (!outcome.Success || !outcome.IsCorrect)
        {
            return;
        }

        if (!string.IsNullOrEmpty(outcome.BroadcastNotification))
        {
            await BroadcastNotificationAsync(peers, "Success", outcome.BroadcastNotification, ct).ConfigureAwait(false);
            await BroadcastSystemChatAsync(peers, outcome.BroadcastNotification, ct).ConfigureAwait(false);
        }

        if (outcome.SolvedEvent is not null)
        {
            MessageEnvelope solvedMsg = MessageEnvelope.Create(MessageTypes.PuzzleSolved, outcome.SolvedEvent);
            foreach (IClientConnection peer in peers)
            {
                await peer.SendAsync(solvedMsg, ct).ConfigureAwait(false);
            }

            await BroadcastSystemChatAsync(peers, $"[HOÀN THÀNH] {outcome.SolvedEvent.PuzzleTitle}: {outcome.SolvedEvent.NarrativeMessage}", ct)
                .ConfigureAwait(false);
        }

        foreach (ObjectUnlockedEvent unlockedEvent in outcome.UnlockedEvents)
        {
            MessageEnvelope unlockMsg = MessageEnvelope.Create(MessageTypes.ObjectUnlocked, unlockedEvent);
            foreach (IClientConnection peer in peers)
            {
                await peer.SendAsync(unlockMsg, ct).ConfigureAwait(false);
            }
        }

        await BroadcastRoleGameSnapshotsAsync(room!, ct).ConfigureAwait(false);

        if (matchToSave is not null)
        {
            await PersistMatchSafelyAsync(matchToSave).ConfigureAwait(false);
        }

        if (endedEvent is not null)
        {
            _logger.Success("GAME", $"Room {room!.RoomCode} WON in {endedEvent.DurationSeconds}s (hints={endedEvent.HintCount}).");
            MessageEnvelope endMsg = MessageEnvelope.Create(MessageTypes.GameEnded, endedEvent);
            foreach (IClientConnection peer in peers)
            {
                await peer.SendAsync(endMsg, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task HandleRequestHintAsync(IClientConnection conn, MessageEnvelope envelope, CancellationToken ct)
    {
        if (!TryGetActiveGameContext(conn, out GameRoom? room, out RoomPlayer? player, out string err))
        {
            await SendResponseAsync(conn, MessageTypes.RequestHintResponse,
                new RequestHintResponse { Success = false, Message = err }, envelope.RequestId, ct);
            return;
        }

        RequestHintRequest? req = envelope.DeserializePayload<RequestHintRequest>();

        HintRequestOutcome outcome;
        List<IClientConnection> peers;
        lock (room!.SyncRoot)
        {
            outcome = room.Engine!.RequestHint(req?.PuzzleId);
            peers = GetConnectedPeersLocked(room);
        }

        await SendResponseAsync(conn, MessageTypes.RequestHintResponse, new RequestHintResponse
        {
            Success = outcome.Success,
            Message = outcome.Message,
            PuzzleId = outcome.PuzzleId,
            PuzzleTitle = outcome.PuzzleTitle,
            HintLevel = outcome.HintLevel,
            HintText = outcome.HintText,
            TotalHintsUsed = outcome.TotalHintsUsed
        }, envelope.RequestId, ct);

        if (outcome.Success && outcome.PuzzleId is not null && outcome.HintText is not null)
        {
            var hintEvent = new HintReceivedEvent
            {
                RequestedByUsername = player!.Username,
                PuzzleId = outcome.PuzzleId,
                PuzzleTitle = outcome.PuzzleTitle ?? outcome.PuzzleId,
                HintLevel = outcome.HintLevel,
                HintText = outcome.HintText,
                TotalHintsUsed = outcome.TotalHintsUsed
            };

            MessageEnvelope hintMsg = MessageEnvelope.Create(MessageTypes.HintReceived, hintEvent);
            foreach (IClientConnection peer in peers)
            {
                await peer.SendAsync(hintMsg, ct).ConfigureAwait(false);
            }

            await BroadcastSystemChatAsync(peers,
                $"[GỢI Ý #{outcome.HintLevel} – {hintEvent.PuzzleTitle}] {outcome.HintText}", ct)
                .ConfigureAwait(false);

            await BroadcastRoleGameSnapshotsAsync(room!, ct).ConfigureAwait(false);
        }
    }

    // ==================== HELPERS ====================

    private async Task RemovePlayerFromRoomAsync(
        IClientConnection? leavingConnection,
        string roomCode,
        int userId,
        string username,
        bool isDisconnect)
    {
        if (leavingConnection is not null)
        {
            leavingConnection.CurrentRoomCode = null;
        }
        GameRoom? room = _roomManager.GetRoom(roomCode);
        if (room is null)
        {
            return;
        }

        List<IClientConnection> remainingPeers = [];
        RoomSnapshotDto? updatedLobby = null;
        GameEndedEvent? abortedEvent = null;
        MatchPersistencePayload? matchToSave = null;
        bool wasPlaying = false;

        lock (room.SyncRoot)
        {
            RoomPlayer? leaving = room.FindPlayer(userId);
            if (leaving is null)
            {
                return;
            }

            wasPlaying = room.State == RoomState.Playing && room.Engine is not null;

            if (wasPlaying && room.Engine!.TryAbort())
            {
                room.State = RoomState.Aborted;
                room.CancelTimer();

                if (!room.MatchResultPersisted)
                {
                    room.MatchResultPersisted = true;
                    matchToSave = BuildMatchPersistencePayload(room, MatchResult.Aborted);
                }

                string actionText = isDisconnect ? "mất kết nối đột ngột" : "đã rời khỏi trận đấu";
                abortedEvent = BuildGameEndedEvent(room, MatchResult.Aborted,
                    $"Người chơi {username} {actionText}. Trận đấu bị hủy an toàn.");
            }

            room.Players.Remove(leaving);

            if (room.Players.Count > 0)
            {
                if (room.OwnerUserId == userId)
                {
                    room.OwnerUserId = room.Players[0].UserId;
                }

                if (!wasPlaying && (room.State == RoomState.Waiting || room.State == RoomState.Ready))
                {
                    room.RefreshLobbyReadyState();
                }

                updatedLobby = room.BuildLobbySnapshot();
                remainingPeers = GetConnectedPeersLocked(room);
            }
        }

        _roomManager.TryRemoveEmptyRoom(roomCode);

        if (matchToSave is not null)
        {
            await PersistMatchSafelyAsync(matchToSave).ConfigureAwait(false);
        }

        if (remainingPeers.Count > 0)
        {
            var disconnectEvent = new PlayerDisconnectedEvent
            {
                RoomCode = roomCode,
                Username = username,
                Message = isDisconnect
                    ? $"{username} đã ngắt kết nối khỏi phòng."
                    : $"{username} đã rời khỏi phòng.",
                MatchAborted = wasPlaying
            };

            MessageEnvelope discMsg = MessageEnvelope.Create(MessageTypes.PlayerDisconnected, disconnectEvent);
            foreach (IClientConnection peer in remainingPeers)
            {
                await peer.SendAsync(discMsg).ConfigureAwait(false);
            }

            if (abortedEvent is not null)
            {
                MessageEnvelope endMsg = MessageEnvelope.Create(MessageTypes.GameEnded, abortedEvent);
                foreach (IClientConnection peer in remainingPeers)
                {
                    await peer.SendAsync(endMsg).ConfigureAwait(false);
                }
            }

            if (updatedLobby is not null)
            {
                await BroadcastRoomSnapshotAsync(remainingPeers, updatedLobby, CancellationToken.None).ConfigureAwait(false);
                await BroadcastSystemChatAsync(remainingPeers, disconnectEvent.Message, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private bool TryGetActiveGameContext(
        IClientConnection conn,
        out GameRoom? room,
        out RoomPlayer? player,
        out string error)
    {
        room = null;
        player = null;

        if (!conn.IsAuthenticated || conn.UserId is null)
        {
            error = "Bạn cần đăng nhập để thực hiện thao tác này.";
            return false;
        }

        room = _roomManager.GetRoom(conn.CurrentRoomCode);
        if (room is null)
        {
            error = "Bạn hiện không ở trong phòng nào.";
            return false;
        }

        lock (room.SyncRoot)
        {
            if (room.Engine is null)
            {
                error = "Phòng chưa bắt đầu trận đấu.";
                return false;
            }

            player = room.FindPlayer(conn.UserId.Value);
            if (player is null || player.Role == PlayerRole.None)
            {
                error = "Bạn không phải người chơi hợp lệ trong trận đấu này.";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    private async Task<bool> EnsureAuthenticatedAsync(IClientConnection conn, string? requestId, CancellationToken ct)
    {
        if (conn.IsAuthenticated && conn.UserId.HasValue)
        {
            return true;
        }

        await SendErrorAsync(conn, "UNAUTHORIZED", "Yêu cầu cần đăng nhập trước.", requestId, ct).ConfigureAwait(false);
        return false;
    }

    private static List<IClientConnection> GetConnectedPeersLocked(GameRoom room)
    {
        return room.Players.Where(p => p.IsConnected && !p.Connection.IsDisposed).Select(p => p.Connection).ToList();
    }

    private static async Task BroadcastRoomSnapshotAsync(List<IClientConnection> peers, RoomSnapshotDto snapshot, CancellationToken ct)
    {
        MessageEnvelope msg = MessageEnvelope.Create(MessageTypes.RoomStateUpdated, snapshot);
        foreach (IClientConnection peer in peers)
        {
            await peer.SendAsync(msg, ct).ConfigureAwait(false);
        }
    }

    private static async Task BroadcastSystemChatAsync(List<IClientConnection> peers, string text, CancellationToken ct)
    {
        var dto = new ChatMessageDto
        {
            SenderUsername = "SYSTEM",
            SenderRole = PlayerRole.None,
            IsSystem = true,
            Text = text,
            TimestampUtc = DateTime.UtcNow
        };

        MessageEnvelope msg = MessageEnvelope.Create(MessageTypes.ChatMessageReceived, dto);
        foreach (IClientConnection peer in peers)
        {
            await peer.SendAsync(msg, ct).ConfigureAwait(false);
        }
    }

    private static async Task BroadcastNotificationAsync(List<IClientConnection> peers, string severity, string message, CancellationToken ct)
    {
        var dto = new SystemNotificationEvent
        {
            Severity = severity,
            Message = message,
            TimestampUtc = DateTime.UtcNow
        };

        MessageEnvelope msg = MessageEnvelope.Create(MessageTypes.SystemNotification, dto);
        foreach (IClientConnection peer in peers)
        {
            await peer.SendAsync(msg, ct).ConfigureAwait(false);
        }
    }

    private static async Task BroadcastRoleGameSnapshotsAsync(GameRoom room, CancellationToken ct)
    {
        List<(IClientConnection Conn, GameStateSnapshotDto Snapshot)> snapshots = [];
        lock (room.SyncRoot)
        {
            if (room.Engine is null)
            {
                return;
            }

            foreach (RoomPlayer player in room.Players.Where(p => p.IsConnected && p.Role != PlayerRole.None))
            {
                bool partnerConnected = room.Players.Any(other => other.UserId != player.UserId && other.IsConnected);
                snapshots.Add((player.Connection, room.Engine.BuildSnapshotFor(player.Role, partnerConnected)));
            }
        }

        foreach ((IClientConnection conn, GameStateSnapshotDto snapshot) in snapshots)
        {
            await conn.SendAsync(MessageEnvelope.Create(MessageTypes.GameStateUpdated, snapshot), ct).ConfigureAwait(false);
        }
    }

    private static async Task SendRoleSnapshotAsync(GameRoom room, IClientConnection conn, PlayerRole role, bool partnerConnected)
    {
        GameStateSnapshotDto? snapshot = null;
        lock (room.SyncRoot)
        {
            if (room.Engine is not null && role != PlayerRole.None)
            {
                snapshot = room.Engine.BuildSnapshotFor(role, partnerConnected);
            }
        }

        if (snapshot is not null)
        {
            await conn.SendAsync(MessageEnvelope.Create(MessageTypes.GameStateUpdated, snapshot)).ConfigureAwait(false);
        }
    }

    private static GameEndedEvent BuildGameEndedEvent(GameRoom room, MatchResult result, string reason)
    {
        GameSessionEngine engine = room.Engine!;
        return new GameEndedEvent
        {
            RoomCode = room.RoomCode,
            Result = result,
            Reason = reason,
            DurationSeconds = engine.GetElapsedSeconds(),
            SolvedPuzzleCount = engine.SolvedPuzzleCount,
            TotalPuzzles = LabContentCatalog.Puzzles.Count,
            HintCount = engine.HintCount,
            ScientistUsername = engine.ScientistUsername,
            OperatorUsername = engine.OperatorUsername
        };
    }

    private static MatchPersistencePayload BuildMatchPersistencePayload(GameRoom room, MatchResult result)
    {
        GameSessionEngine engine = room.Engine!;
        return new MatchPersistencePayload(
            room.RoomCode,
            engine.StartedAtUtc,
            engine.EndedAtUtc ?? DateTime.UtcNow,
            result,
            engine.GetElapsedSeconds(),
            engine.SolvedPuzzleCount,
            engine.HintCount,
            [
                (engine.ScientistUserId, PlayerRole.Scientist),
                (engine.OperatorUserId, PlayerRole.Operator)
            ]);
    }

    private async Task PersistMatchSafelyAsync(MatchPersistencePayload payload)
    {
        try
        {
            int matchId = await _matchRepository.SaveMatchAsync(
                payload.RoomCode,
                payload.StartedAtUtc,
                payload.EndedAtUtc,
                payload.Result,
                payload.DurationSeconds,
                payload.SolvedPuzzleCount,
                payload.HintCount,
                payload.Participants).ConfigureAwait(false);

            _logger.Info("DB", $"Saved match #{matchId} (Room={payload.RoomCode}, Result={payload.Result}, Solved={payload.SolvedPuzzleCount}/7).");
        }
        catch (Exception ex)
        {
            _logger.Error("DB", $"Failed to persist match for room {payload.RoomCode}: {ex.Message}");
        }
    }

    private static Task SendResponseAsync<TPayload>(
        IClientConnection conn,
        string type,
        TPayload payload,
        string? requestId,
        CancellationToken ct)
    {
        return conn.SendAsync(MessageEnvelope.Create(type, payload, requestId), ct);
    }

    private static Task SendErrorAsync(
        IClientConnection conn,
        string code,
        string message,
        string? requestId,
        CancellationToken ct)
    {
        var error = new ErrorPayload { Code = code, Message = message };
        return conn.SendAsync(MessageEnvelope.Create(MessageTypes.Error, error, requestId), ct);
    }

    private sealed record PendingReconnectSession(
        int UserId,
        string Username,
        string RoomCode,
        string SessionToken,
        CancellationTokenSource GraceCts);

    private sealed record MatchPersistencePayload(
        string RoomCode,
        DateTime StartedAtUtc,
        DateTime EndedAtUtc,
        MatchResult Result,
        int DurationSeconds,
        int SolvedPuzzleCount,
        int HintCount,
        IReadOnlyList<(int UserId, PlayerRole Role)> Participants);
}
