namespace EscapeTogether.Shared.Protocol;

/// <summary>
/// Canonical message type names exchanged in <see cref="MessageEnvelope.Type"/>.
/// </summary>
public static class MessageTypes
{
    // Connection & System
    public const string Ping = "Ping";
    public const string Pong = "Pong";
    public const string Error = "Error";
    public const string SystemNotification = "SystemNotification";
    public const string ServerShutdown = "ServerShutdown";

    // Authentication & Match History
    public const string RegisterRequest = "RegisterRequest";
    public const string RegisterResponse = "RegisterResponse";
    public const string LoginRequest = "LoginRequest";
    public const string LoginResponse = "LoginResponse";
    public const string ResumeSessionRequest = "ResumeSessionRequest";
    public const string ResumeSessionResponse = "ResumeSessionResponse";
    public const string LogoutRequest = "LogoutRequest";
    public const string LogoutResponse = "LogoutResponse";
    public const string GetMatchHistoryRequest = "GetMatchHistoryRequest";
    public const string GetMatchHistoryResponse = "GetMatchHistoryResponse";

    // Lobby Management
    public const string CreateRoomRequest = "CreateRoomRequest";
    public const string CreateRoomResponse = "CreateRoomResponse";
    public const string JoinRoomRequest = "JoinRoomRequest";
    public const string JoinRoomResponse = "JoinRoomResponse";
    public const string LeaveRoomRequest = "LeaveRoomRequest";
    public const string LeaveRoomResponse = "LeaveRoomResponse";
    public const string SetReadyRequest = "SetReadyRequest";
    public const string SetReadyResponse = "SetReadyResponse";
    public const string StartGameRequest = "StartGameRequest";
    public const string StartGameResponse = "StartGameResponse";
    public const string ReturnToLobbyRequest = "ReturnToLobbyRequest";
    public const string ReturnToLobbyResponse = "ReturnToLobbyResponse";
    public const string RoomStateUpdated = "RoomStateUpdated";
    public const string PlayerDisconnected = "PlayerDisconnected";

    // Real-Time Chat
    public const string SendChatRequest = "SendChatRequest";
    public const string SendChatResponse = "SendChatResponse";
    public const string ChatMessageReceived = "ChatMessageReceived";

    // Gameplay & Cooperative Puzzles
    public const string GameStarted = "GameStarted";
    public const string GetGameStateRequest = "GetGameStateRequest";
    public const string GetGameStateResponse = "GetGameStateResponse";
    public const string GameStateUpdated = "GameStateUpdated";
    public const string InteractObjectRequest = "InteractObjectRequest";
    public const string InteractObjectResponse = "InteractObjectResponse";
    public const string CollectItemRequest = "CollectItemRequest";
    public const string CollectItemResponse = "CollectItemResponse";
    public const string InspectItemRequest = "InspectItemRequest";
    public const string InspectItemResponse = "InspectItemResponse";
    public const string UseItemRequest = "UseItemRequest";
    public const string UseItemResponse = "UseItemResponse";
    public const string SubmitPuzzleRequest = "SubmitPuzzleRequest";
    public const string SubmitPuzzleResponse = "SubmitPuzzleResponse";
    public const string PuzzleSolved = "PuzzleSolved";
    public const string ObjectUnlocked = "ObjectUnlocked";
    public const string RequestHintRequest = "RequestHintRequest";
    public const string RequestHintResponse = "RequestHintResponse";
    public const string HintReceived = "HintReceived";
    public const string TimerSync = "TimerSync";
    public const string GameEnded = "GameEnded";
}
