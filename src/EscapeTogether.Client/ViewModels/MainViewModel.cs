using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using EscapeTogether.Client.Models;
using EscapeTogether.Client.Mvvm;
using EscapeTogether.Client.Services;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Client.ViewModels;

/// <summary>
/// Root ViewModel orchestrating navigation across all screens, TCP lifecycle,
/// authentication, lobby/chat synchronization, match history, and user settings.
/// All UI mutations triggered from TCP background threads marshal onto WPF Dispatcher.
/// </summary>
public sealed class MainViewModel : ObservableObject, IAsyncDisposable
{
    private readonly SettingsService _settingsService = new();
    private readonly AudioService _audioService = new();
    private readonly GameTransportCoordinator _tcpClient = new();
    private readonly DispatcherTimer _countdownTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _heartbeatTimer;

    private ClientSettings _settings;
    private ClientScreen _currentScreen = ClientScreen.Splash;
    private ClientScreen _settingsReturnScreen = ClientScreen.Login;

    // Session & Connection
    private bool _isConnected;
    private bool _isBusy;
    private bool _isReconnecting;
    private int? _currentUserId;
    private string _currentUsername = string.Empty;
    private string? _sessionToken;
    private int? _lastPingMs;
    private string _statusMessage = string.Empty;
    private bool _statusIsError;

    // Toast notification
    private string _toastMessage = string.Empty;
    private string _toastSeverity = "Info";

    // Auth forms
    private string _loginUsername = string.Empty;
    private string _registerUsername = string.Empty;

    // Lobby & Chat
    private RoomSnapshotDto? _currentRoom;
    private string _joinRoomCodeInput = string.Empty;
    private string _chatInputText = string.Empty;

    // End of match
    private GameEndedEvent? _lastGameEnded;

    // Settings editor fields
    private bool _settingsUseInternetMode;
    private string _settingsHost = ProtocolConstants.DefaultHost;
    private string _settingsPort = ProtocolConstants.DefaultPort.ToString();
    private string _settingsInternetUrl = "ws://127.0.0.1:8080/ws";
    private double _settingsMusicVolume = 0.35;
    private double _settingsSfxVolume = 0.70;
    private bool _settingsIsMuted;
    private bool _settingsIsFullscreen;

    public MainViewModel()
    {
        _settings = _settingsService.Load();
        LoadSettingsIntoEditor();
        _audioService.ApplySettings(_settings);

        Gameplay = new GameplayViewModel(_tcpClient, _audioService, ShowToast);

        _tcpClient.ServerEventReceived += OnServerEventReceived;
        _tcpClient.Disconnected += OnTcpDisconnected;

        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _countdownTimer.Tick += (_, _) => Gameplay.TickLocalCountdown();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastMessage = string.Empty;
        };

        _heartbeatTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _heartbeatTimer.Tick += async (_, _) => await SendHeartbeatPingAsync();

        // Navigation Commands
        NavigateToRegisterCommand = new RelayCommand(() => { ClearStatus(); CurrentScreen = ClientScreen.Register; _audioService.PlayClick(); });
        NavigateToLoginCommand = new RelayCommand(() => { ClearStatus(); CurrentScreen = ClientScreen.Login; _audioService.PlayClick(); });
        NavigateToMainMenuCommand = new RelayCommand(() => { ClearStatus(); CurrentScreen = ClientScreen.MainMenu; _audioService.PlayClick(); });
        NavigateToCreateRoomCommand = new RelayCommand(() => { ClearStatus(); CurrentScreen = ClientScreen.CreateRoom; _audioService.PlayClick(); });
        NavigateToJoinRoomCommand = new RelayCommand(() => { ClearStatus(); JoinRoomCodeInput = string.Empty; CurrentScreen = ClientScreen.JoinRoom; _audioService.PlayClick(); });
        NavigateToHowToPlayCommand = new RelayCommand(() => { ClearStatus(); CurrentScreen = ClientScreen.HowToPlay; _audioService.PlayClick(); });
        OpenSettingsCommand = new RelayCommand(OpenSettings);
        CloseSettingsCommand = new RelayCommand(() => { CurrentScreen = _settingsReturnScreen; _audioService.PlayClick(); });
        OpenHistoryCommand = new AsyncRelayCommand(OpenMatchHistoryAsync);
        ExitGameCommand = new RelayCommand(() => Application.Current.Shutdown());

        // Action Commands
        LogoutCommand = new AsyncRelayCommand(LogoutAsync);
        CreateRoomCommand = new AsyncRelayCommand(CreateRoomAsync);
        JoinRoomCommand = new AsyncRelayCommand(JoinRoomAsync);
        LeaveRoomCommand = new AsyncRelayCommand(LeaveRoomAsync);
        ToggleReadyCommand = new AsyncRelayCommand(ToggleReadyAsync);
        StartGameCommand = new AsyncRelayCommand(StartGameAsync);
        ReturnToLobbyCommand = new AsyncRelayCommand(ReturnToLobbyAsync);
        SendChatCommand = new AsyncRelayCommand(SendChatAsync);
        CopyRoomCodeCommand = new RelayCommand(CopyRoomCode);
        SaveSettingsCommand = new RelayCommand(SaveSettings);
        ToggleQuickMuteCommand = new RelayCommand(ToggleQuickMute);
        RefreshHistoryCommand = new AsyncRelayCommand(LoadMatchHistoryAsync);
    }

    public event Action<bool>? FullscreenChanged;

    public GameplayViewModel Gameplay { get; }
    public ObservableCollection<ChatEntryViewModel> ChatMessages { get; } = [];
    public ObservableCollection<MatchHistoryEntryDto> MatchHistory { get; } = [];

    // Commands
    public ICommand NavigateToRegisterCommand { get; }
    public ICommand NavigateToLoginCommand { get; }
    public ICommand NavigateToMainMenuCommand { get; }
    public ICommand NavigateToCreateRoomCommand { get; }
    public ICommand NavigateToJoinRoomCommand { get; }
    public ICommand NavigateToHowToPlayCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand CloseSettingsCommand { get; }
    public ICommand OpenHistoryCommand { get; }
    public ICommand ExitGameCommand { get; }
    public ICommand LogoutCommand { get; }
    public ICommand CreateRoomCommand { get; }
    public ICommand JoinRoomCommand { get; }
    public ICommand LeaveRoomCommand { get; }
    public ICommand ToggleReadyCommand { get; }
    public ICommand StartGameCommand { get; }
    public ICommand ReturnToLobbyCommand { get; }
    public ICommand SendChatCommand { get; }
    public ICommand CopyRoomCodeCommand { get; }
    public ICommand SaveSettingsCommand { get; }
    public ICommand ToggleQuickMuteCommand { get; }
    public ICommand RefreshHistoryCommand { get; }

    public ClientScreen CurrentScreen
    {
        get => _currentScreen;
        set
        {
            if (SetProperty(ref _currentScreen, value))
            {
                OnPropertyChanged(nameof(IsSplashVisible));
                OnPropertyChanged(nameof(IsLoginVisible));
                OnPropertyChanged(nameof(IsRegisterVisible));
                OnPropertyChanged(nameof(IsMainMenuVisible));
                OnPropertyChanged(nameof(IsCreateRoomVisible));
                OnPropertyChanged(nameof(IsJoinRoomVisible));
                OnPropertyChanged(nameof(IsLobbyVisible));
                OnPropertyChanged(nameof(IsGameplayVisible));
                OnPropertyChanged(nameof(IsVictoryVisible));
                OnPropertyChanged(nameof(IsDefeatVisible));
                OnPropertyChanged(nameof(IsHistoryVisible));
                OnPropertyChanged(nameof(IsSettingsVisible));
                OnPropertyChanged(nameof(IsHowToPlayVisible));
            }
        }
    }

    public bool IsSplashVisible => _currentScreen == ClientScreen.Splash;
    public bool IsLoginVisible => _currentScreen == ClientScreen.Login;
    public bool IsRegisterVisible => _currentScreen == ClientScreen.Register;
    public bool IsMainMenuVisible => _currentScreen == ClientScreen.MainMenu;
    public bool IsCreateRoomVisible => _currentScreen == ClientScreen.CreateRoom;
    public bool IsJoinRoomVisible => _currentScreen == ClientScreen.JoinRoom;
    public bool IsLobbyVisible => _currentScreen == ClientScreen.Lobby;
    public bool IsGameplayVisible => _currentScreen == ClientScreen.Gameplay;
    public bool IsVictoryVisible => _currentScreen == ClientScreen.Victory;
    public bool IsDefeatVisible => _currentScreen == ClientScreen.Defeat;
    public bool IsHistoryVisible => _currentScreen == ClientScreen.MatchHistory;
    public bool IsSettingsVisible => _currentScreen == ClientScreen.Settings;
    public bool IsHowToPlayVisible => _currentScreen == ClientScreen.HowToPlay;

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            SetProperty(ref _isConnected, value);
            OnPropertyChanged(nameof(ConnectionBadgeText));
            OnPropertyChanged(nameof(WindowTitle));
            OnPropertyChanged(nameof(PingDisplayText));
        }
    }

    public string WindowTitle => _settings.ConnectionMode == ConnectionMode.InternetWebSocket
        ? "Escape Together – The Forgotten Lab [Internet WSS]"
        : "Escape Together – The Forgotten Lab [LAN Raw TCP]";

    public string PingDisplayText => _lastPingMs.HasValue && IsConnected
        ? $"📶 {_lastPingMs.Value} ms"
        : string.Empty;

    public string ConnectionBadgeText
    {
        get
        {
            string modeTag = _settings.ConnectionMode == ConnectionMode.InternetWebSocket ? "Internet WSS" : "LAN TCP";
            string target = _settings.ConnectionMode == ConnectionMode.InternetWebSocket
                ? _settings.InternetServerUrl
                : $"{_settings.ServerHost}:{_settings.ServerPort}";
            string rtt = _lastPingMs.HasValue && IsConnected ? $" • {_lastPingMs.Value} ms" : string.Empty;
            return IsConnected
                ? $"● {modeTag} ({target}){rtt}"
                : $"○ Ngoại tuyến [{modeTag}] ({target})";
        }
    }

    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }
    public string CurrentUsername { get => _currentUsername; private set => SetProperty(ref _currentUsername, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    public string ToastMessage { get => _toastMessage; private set => SetProperty(ref _toastMessage, value); }
    public string ToastSeverity { get => _toastSeverity; private set => SetProperty(ref _toastSeverity, value); }

    public string LoginUsername { get => _loginUsername; set => SetProperty(ref _loginUsername, value); }
    public string RegisterUsername { get => _registerUsername; set => SetProperty(ref _registerUsername, value); }
    public string JoinRoomCodeInput { get => _joinRoomCodeInput; set => SetProperty(ref _joinRoomCodeInput, value); }
    public string ChatInputText { get => _chatInputText; set => SetProperty(ref _chatInputText, value); }

    public RoomSnapshotDto? CurrentRoom
    {
        get => _currentRoom;
        private set
        {
            SetProperty(ref _currentRoom, value);
            OnPropertyChanged(nameof(IsRoomOwner));
            OnPropertyChanged(nameof(IsSelfReady));
            OnPropertyChanged(nameof(ReadyButtonText));
            OnPropertyChanged(nameof(CanStartCurrentRoom));
            OnPropertyChanged(nameof(LobbyStatusHint));
        }
    }

    public bool IsRoomOwner => _currentRoom is not null && _currentUserId.HasValue && _currentRoom.OwnerUserId == _currentUserId.Value;
    public bool IsSelfReady => _currentRoom?.Players.FirstOrDefault(p => p.UserId == _currentUserId)?.IsReady ?? false;
    public string ReadyButtonText => IsSelfReady ? "Hủy Sẵn Sàng" : "Sẵn Sàng";
    public bool CanStartCurrentRoom => IsRoomOwner && (_currentRoom?.CanStart ?? false);

    public string LobbyStatusHint
    {
        get
        {
            if (_currentRoom is null) return string.Empty;
            if (_currentRoom.Players.Count < 2) return "Đang chờ người chơi thứ 2 nhập mã phòng tham gia...";
            if (!_currentRoom.CanStart) return "Cả hai người chơi cần nhấn 'Sẵn Sàng' để bắt đầu.";
            return IsRoomOwner ? "Đã sẵn sàng! Nhấn 'Bắt Đầu Trò Chơi' để vào phòng thí nghiệm." : "Cả hai đã sẵn sàng! Đang chờ chủ phòng bắt đầu...";
        }
    }

    public GameEndedEvent? LastGameEnded
    {
        get => _lastGameEnded;
        private set
        {
            SetProperty(ref _lastGameEnded, value);
            OnPropertyChanged(nameof(DefeatHeadline));
            OnPropertyChanged(nameof(CanReturnToLobbyAfterEnd));
        }
    }

    public string DefeatHeadline => _lastGameEnded?.Result == MatchResult.Aborted
        ? "TRẬN ĐẤU BỊ HỦY"
        : "HẾT THỜI GIAN — PHONG TỎA VĨNH VIỄN";

    public bool CanReturnToLobbyAfterEnd => _currentRoom is not null;

    // Settings properties
    public bool SettingsUseInternetMode
    {
        get => _settingsUseInternetMode;
        set
        {
            if (SetProperty(ref _settingsUseInternetMode, value))
            {
                OnPropertyChanged(nameof(SettingsUseLanMode));
            }
        }
    }

    public bool SettingsUseLanMode
    {
        get => !_settingsUseInternetMode;
        set => SettingsUseInternetMode = !value;
    }

    public string SettingsHost { get => _settingsHost; set => SetProperty(ref _settingsHost, value); }
    public string SettingsPort { get => _settingsPort; set => SetProperty(ref _settingsPort, value); }
    public string SettingsInternetUrl { get => _settingsInternetUrl; set => SetProperty(ref _settingsInternetUrl, value); }
    public double SettingsMusicVolume { get => _settingsMusicVolume; set => SetProperty(ref _settingsMusicVolume, value); }
    public double SettingsSfxVolume { get => _settingsSfxVolume; set => SetProperty(ref _settingsSfxVolume, value); }
    public bool SettingsIsMuted { get => _settingsIsMuted; set => SetProperty(ref _settingsIsMuted, value); }
    public bool SettingsIsFullscreen { get => _settingsIsFullscreen; set => SetProperty(ref _settingsIsFullscreen, value); }
    public string QuickMuteLabel => _settings.IsMuted ? "🔇 Tắt tiếng" : "🔊 Âm thanh";

    public async Task InitializeSplashAsync()
    {
        FullscreenChanged?.Invoke(_settings.IsFullscreen);
        await Task.Delay(1200);
        _audioService.StartAmbient();
        CurrentScreen = ClientScreen.Login;
    }

    public async Task LoginAsync(string password)
    {
        ClearStatus();
        if (string.IsNullOrWhiteSpace(LoginUsername) || string.IsNullOrEmpty(password))
        {
            SetStatus("Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.", isError: true);
            return;
        }

        _audioService.PlayClick();
        IsBusy = true;
        try
        {
            await EnsureConnectedAsync();
            LoginResponse res = await _tcpClient.SendRequestAsync<LoginRequest, LoginResponse>(
                MessageTypes.LoginRequest,
                new LoginRequest { Username = LoginUsername.Trim(), Password = password });

            if (!res.Success || !res.UserId.HasValue || string.IsNullOrEmpty(res.Username))
            {
                SetStatus(res.Message, isError: true);
                _audioService.PlayPuzzleFail();
                return;
            }

            _currentUserId = res.UserId.Value;
            CurrentUsername = res.Username;
            _sessionToken = res.SessionToken;
            CurrentScreen = ClientScreen.MainMenu;
            ShowToast($"Chào mừng trở lại, {CurrentUsername}!", "Success");
            _ = SendHeartbeatPingAsync();
        }
        catch (Exception ex)
        {
            SetStatus($"Không thể kết nối hoặc đăng nhập: {ex.Message}", isError: true);
            _audioService.PlayPuzzleFail();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RegisterAsync(string password, string confirmPassword)
    {
        ClearStatus();
        if (string.IsNullOrWhiteSpace(RegisterUsername) || string.IsNullOrEmpty(password))
        {
            SetStatus("Vui lòng nhập đầy đủ thông tin đăng ký.", isError: true);
            return;
        }

        if (password != confirmPassword)
        {
            SetStatus("Mật khẩu xác nhận không khớp.", isError: true);
            return;
        }

        _audioService.PlayClick();
        IsBusy = true;
        try
        {
            await EnsureConnectedAsync();
            RegisterResponse res = await _tcpClient.SendRequestAsync<RegisterRequest, RegisterResponse>(
                MessageTypes.RegisterRequest,
                new RegisterRequest { Username = RegisterUsername.Trim(), Password = password });

            if (!res.Success)
            {
                SetStatus(res.Message, isError: true);
                _audioService.PlayPuzzleFail();
                return;
            }

            LoginUsername = RegisterUsername.Trim();
            CurrentScreen = ClientScreen.Login;
            SetStatus(res.Message, isError: false);
            ShowToast("Đăng ký thành công! Hãy đăng nhập.", "Success");
        }
        catch (Exception ex)
        {
            SetStatus($"Lỗi đăng ký: {ex.Message}", isError: true);
            _audioService.PlayPuzzleFail();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LogoutAsync()
    {
        _audioService.PlayClick();
        try
        {
            if (_tcpClient.IsConnected)
            {
                await _tcpClient.SendRequestAsync<LogoutRequest, LogoutResponse>(
                    MessageTypes.LogoutRequest, new LogoutRequest());
            }
        }
        catch { }

        _countdownTimer.Stop();
        _heartbeatTimer.Stop();
        Gameplay.Reset();
        CurrentRoom = null;
        ChatMessages.Clear();
        _currentUserId = null;
        _sessionToken = null;
        _lastPingMs = null;
        CurrentUsername = string.Empty;
        CurrentScreen = ClientScreen.Login;
        OnPropertyChanged(nameof(ConnectionBadgeText));
        OnPropertyChanged(nameof(PingDisplayText));
        ShowToast("Đã đăng xuất an toàn.", "Info");
    }

    private async Task CreateRoomAsync()
    {
        ClearStatus();
        _audioService.PlayClick();
        IsBusy = true;
        try
        {
            CreateRoomResponse res = await _tcpClient.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(
                MessageTypes.CreateRoomRequest, new CreateRoomRequest());

            if (!res.Success || res.Room is null)
            {
                SetStatus(res.Message, isError: true);
                return;
            }

            ChatMessages.Clear();
            CurrentRoom = res.Room;
            CurrentScreen = ClientScreen.Lobby;
            ShowToast($"Đã tạo phòng {res.Room.RoomCode}! Chia sẻ mã cho đồng đội.", "Success");
        }
        catch (Exception ex)
        {
            SetStatus($"Lỗi tạo phòng: {ex.Message}", isError: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task JoinRoomAsync()
    {
        ClearStatus();
        _audioService.PlayClick();
        if (string.IsNullOrWhiteSpace(JoinRoomCodeInput))
        {
            SetStatus("Vui lòng nhập mã phòng 6 ký tự.", isError: true);
            return;
        }

        IsBusy = true;
        try
        {
            JoinRoomResponse res = await _tcpClient.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(
                MessageTypes.JoinRoomRequest,
                new JoinRoomRequest { RoomCode = JoinRoomCodeInput.Trim().ToUpperInvariant() });

            if (!res.Success || res.Room is null)
            {
                SetStatus(res.Message, isError: true);
                _audioService.PlayPuzzleFail();
                return;
            }

            ChatMessages.Clear();
            CurrentRoom = res.Room;
            CurrentScreen = ClientScreen.Lobby;
            ShowToast($"Đã vào phòng {res.Room.RoomCode}!", "Success");
        }
        catch (Exception ex)
        {
            SetStatus($"Lỗi tham gia phòng: {ex.Message}", isError: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LeaveRoomAsync()
    {
        _audioService.PlayClick();
        try
        {
            if (_tcpClient.IsConnected && CurrentRoom is not null)
            {
                await _tcpClient.SendRequestAsync<LeaveRoomRequest, LeaveRoomResponse>(
                    MessageTypes.LeaveRoomRequest, new LeaveRoomRequest());
            }
        }
        catch { }

        _countdownTimer.Stop();
        Gameplay.Reset();
        CurrentRoom = null;
        ChatMessages.Clear();
        CurrentScreen = ClientScreen.MainMenu;
    }

    private async Task ToggleReadyAsync()
    {
        _audioService.PlayClick();
        try
        {
            SetReadyResponse res = await _tcpClient.SendRequestAsync<SetReadyRequest, SetReadyResponse>(
                MessageTypes.SetReadyRequest,
                new SetReadyRequest { IsReady = !IsSelfReady });

            if (!res.Success)
            {
                ShowToast(res.Message, "Warning");
            }
            else if (res.Room is not null)
            {
                CurrentRoom = res.Room;
            }
        }
        catch (Exception ex)
        {
            ShowToast(ex.Message, "Danger");
        }
    }

    private async Task StartGameAsync()
    {
        _audioService.PlayClick();
        try
        {
            StartGameResponse res = await _tcpClient.SendRequestAsync<StartGameRequest, StartGameResponse>(
                MessageTypes.StartGameRequest, new StartGameRequest());

            if (!res.Success)
            {
                ShowToast(res.Message, "Warning");
                _audioService.PlayPuzzleFail();
            }
        }
        catch (Exception ex)
        {
            ShowToast(ex.Message, "Danger");
        }
    }

    private async Task ReturnToLobbyAsync()
    {
        _audioService.PlayClick();
        try
        {
            ReturnToLobbyResponse res = await _tcpClient.SendRequestAsync<ReturnToLobbyRequest, ReturnToLobbyResponse>(
                MessageTypes.ReturnToLobbyRequest, new ReturnToLobbyRequest());

            if (res.Success && res.Room is not null)
            {
                Gameplay.Reset();
                CurrentRoom = res.Room;
                CurrentScreen = ClientScreen.Lobby;
            }
            else
            {
                ShowToast(res.Message, "Warning");
                CurrentScreen = ClientScreen.MainMenu;
            }
        }
        catch (Exception ex)
        {
            ShowToast(ex.Message, "Danger");
            CurrentScreen = ClientScreen.MainMenu;
        }
    }

    private async Task SendChatAsync()
    {
        string text = ChatInputText.Trim();
        if (string.IsNullOrEmpty(text)) return;

        ChatInputText = string.Empty;
        try
        {
            SendChatResponse res = await _tcpClient.SendRequestAsync<SendChatRequest, SendChatResponse>(
                MessageTypes.SendChatRequest,
                new SendChatRequest { Text = text });

            if (!res.Success)
            {
                ShowToast(res.Message, "Warning");
            }
        }
        catch (Exception ex)
        {
            ShowToast($"Không thể gửi tin nhắn: {ex.Message}", "Danger");
        }
    }

    private async Task OpenMatchHistoryAsync()
    {
        _audioService.PlayClick();
        CurrentScreen = ClientScreen.MatchHistory;
        await LoadMatchHistoryAsync();
    }

    private async Task LoadMatchHistoryAsync()
    {
        IsBusy = true;
        try
        {
            GetMatchHistoryResponse res = await _tcpClient.SendRequestAsync<GetMatchHistoryRequest, GetMatchHistoryResponse>(
                MessageTypes.GetMatchHistoryRequest,
                new GetMatchHistoryRequest { Limit = 50 });

            MatchHistory.Clear();
            if (res.Success)
            {
                foreach (MatchHistoryEntryDto item in res.Matches)
                {
                    MatchHistory.Add(item);
                }
            }
        }
        catch (Exception ex)
        {
            ShowToast($"Không thể tải lịch sử trận đấu: {ex.Message}", "Danger");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenSettings()
    {
        _audioService.PlayClick();
        _settingsReturnScreen = CurrentScreen == ClientScreen.Settings ? ClientScreen.MainMenu : CurrentScreen;
        LoadSettingsIntoEditor();
        CurrentScreen = ClientScreen.Settings;
    }

    private void SaveSettings()
    {
        _audioService.PlayClick();
        ConnectionMode desiredMode = SettingsUseInternetMode ? ConnectionMode.InternetWebSocket : ConnectionMode.LanTcp;

        int parsedPort = _settings.ServerPort;
        string host = _settings.ServerHost;
        string internetUrl = _settings.InternetServerUrl;

        if (desiredMode == ConnectionMode.LanTcp)
        {
            if (!int.TryParse(SettingsPort, out parsedPort) || parsedPort is < 1 or > 65535)
            {
                ShowToast("Cổng TCP không hợp lệ (1–65535).", "Danger");
                return;
            }
            host = string.IsNullOrWhiteSpace(SettingsHost) ? ProtocolConstants.DefaultHost : SettingsHost.Trim();
        }
        else
        {
            try
            {
                internetUrl = GameWebSocketClient.NormalizeWebSocketUri(SettingsInternetUrl).ToString();
                SettingsInternetUrl = internetUrl;
            }
            catch (Exception ex)
            {
                ShowToast(ex.Message, "Danger");
                return;
            }
        }

        bool endpointChanged = _settings.ConnectionMode != desiredMode ||
                               !string.Equals(_settings.ServerHost, host, StringComparison.OrdinalIgnoreCase) ||
                               _settings.ServerPort != parsedPort ||
                               !string.Equals(_settings.InternetServerUrl, internetUrl, StringComparison.OrdinalIgnoreCase);

        _settings.ConnectionMode = desiredMode;
        _settings.ServerHost = host;
        _settings.ServerPort = parsedPort;
        _settings.InternetServerUrl = internetUrl;
        _settings.MusicVolume = Math.Clamp(SettingsMusicVolume, 0.0, 1.0);
        _settings.SfxVolume = Math.Clamp(SettingsSfxVolume, 0.0, 1.0);
        _settings.IsMuted = SettingsIsMuted;
        _settings.IsFullscreen = SettingsIsFullscreen;

        _settingsService.Save(_settings);
        _audioService.ApplySettings(_settings);
        FullscreenChanged?.Invoke(_settings.IsFullscreen);
        OnPropertyChanged(nameof(ConnectionBadgeText));
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(QuickMuteLabel));

        if (endpointChanged && _tcpClient.IsConnected && _currentUserId is null)
        {
            _ = _tcpClient.DisconnectAsync(notifyListeners: false);
            IsConnected = false;
        }

        ShowToast("Đã lưu cài đặt!", "Success");
        CurrentScreen = _settingsReturnScreen;
    }

    private void ToggleQuickMute()
    {
        _settings.IsMuted = !_settings.IsMuted;
        SettingsIsMuted = _settings.IsMuted;
        _settingsService.Save(_settings);
        _audioService.ApplySettings(_settings);
        OnPropertyChanged(nameof(QuickMuteLabel));
    }

    private void CopyRoomCode()
    {
        if (CurrentRoom is null) return;
        try
        {
            Clipboard.SetText(CurrentRoom.RoomCode);
            ShowToast($"Đã sao chép mã phòng: {CurrentRoom.RoomCode}", "Info");
        }
        catch { }
    }

    private void LoadSettingsIntoEditor()
    {
        SettingsUseInternetMode = _settings.ConnectionMode == ConnectionMode.InternetWebSocket;
        SettingsHost = _settings.ServerHost;
        SettingsPort = _settings.ServerPort.ToString();
        SettingsInternetUrl = _settings.InternetServerUrl;
        SettingsMusicVolume = _settings.MusicVolume;
        SettingsSfxVolume = _settings.SfxVolume;
        SettingsIsMuted = _settings.IsMuted;
        SettingsIsFullscreen = _settings.IsFullscreen;
    }

    private async Task EnsureConnectedAsync()
    {
        if (_tcpClient.IsConnected)
        {
            IsConnected = true;
            return;
        }

        await _tcpClient.ConnectAsync(_settings);
        IsConnected = true;
        _heartbeatTimer.Start();
    }

    private async Task SendHeartbeatPingAsync()
    {
        if (!_tcpClient.IsConnected)
        {
            return;
        }

        try
        {
            _lastPingMs = await _tcpClient.PingAsync(timeoutMs: 4000);
            OnPropertyChanged(nameof(ConnectionBadgeText));
            OnPropertyChanged(nameof(PingDisplayText));
        }
        catch
        {
            // Disconnection will be reported by the receive loop if socket dropped.
        }
    }

    // ==================== SERVER-PUSHED EVENT DISPATCH ====================

    private void OnServerEventReceived(MessageEnvelope envelope)
    {
        Application.Current?.Dispatcher.BeginInvoke(() => HandleServerEventOnUiThread(envelope));
    }

    private void HandleServerEventOnUiThread(MessageEnvelope envelope)
    {
        switch (envelope.Type)
        {
            case MessageTypes.RoomStateUpdated:
                RoomSnapshotDto? room = envelope.DeserializePayload<RoomSnapshotDto>();
                if (room is not null)
                {
                    CurrentRoom = room;
                }
                break;

            case MessageTypes.ChatMessageReceived:
                ChatMessageDto? chat = envelope.DeserializePayload<ChatMessageDto>();
                if (chat is not null)
                {
                    ChatMessages.Add(new ChatEntryViewModel(chat));
                }
                break;

            case MessageTypes.GameStarted:
                GameStateSnapshotDto? initialGame = envelope.DeserializePayload<GameStateSnapshotDto>();
                if (initialGame is not null)
                {
                    Gameplay.ApplySnapshot(initialGame);
                    CurrentScreen = ClientScreen.Gameplay;
                    _countdownTimer.Start();
                    _audioService.PlayPuzzleSuccess();
                    ShowToast($"Bắt đầu! Vai trò của bạn: {(initialGame.YourRole == PlayerRole.Scientist ? "SCIENTIST (Khu A)" : "OPERATOR (Khu B)")}", "Success");
                }
                break;

            case MessageTypes.GameStateUpdated:
                GameStateSnapshotDto? updatedGame = envelope.DeserializePayload<GameStateSnapshotDto>();
                if (updatedGame is not null)
                {
                    Gameplay.ApplySnapshot(updatedGame);
                }
                break;

            case MessageTypes.PuzzleSolved:
                PuzzleSolvedEvent? solved = envelope.DeserializePayload<PuzzleSolvedEvent>();
                if (solved is not null)
                {
                    _audioService.PlayPuzzleSuccess();
                    ShowToast($"✓ Đã giải {solved.PuzzleTitle} ({solved.SolvedPuzzleCount}/{solved.TotalPuzzles})", "Success");
                }
                break;

            case MessageTypes.ObjectUnlocked:
                ObjectUnlockedEvent? unlocked = envelope.DeserializePayload<ObjectUnlockedEvent>();
                if (unlocked is not null)
                {
                    ShowToast($"🔓 {unlocked.Message}", "Info");
                }
                break;

            case MessageTypes.HintReceived:
                HintReceivedEvent? hint = envelope.DeserializePayload<HintReceivedEvent>();
                if (hint is not null)
                {
                    ShowToast($"💡 Gợi ý #{hint.HintLevel} ({hint.PuzzleTitle}): {hint.HintText}", "Warning");
                }
                break;

            case MessageTypes.TimerSync:
                TimerSyncEvent? sync = envelope.DeserializePayload<TimerSyncEvent>();
                if (sync is not null)
                {
                    Gameplay.ApplyTimerSync(sync);
                }
                break;

            case MessageTypes.GameEnded:
                GameEndedEvent? ended = envelope.DeserializePayload<GameEndedEvent>();
                if (ended is not null)
                {
                    _countdownTimer.Stop();
                    LastGameEnded = ended;
                    if (ended.Result == MatchResult.Won)
                    {
                        _audioService.PlayVictory();
                        CurrentScreen = ClientScreen.Victory;
                    }
                    else
                    {
                        _audioService.PlayDefeat();
                        CurrentScreen = ClientScreen.Defeat;
                    }
                }
                break;

            case MessageTypes.PlayerDisconnected:
                PlayerDisconnectedEvent? disc = envelope.DeserializePayload<PlayerDisconnectedEvent>();
                if (disc is not null)
                {
                    ShowToast(disc.Message, "Warning");
                }
                break;

            case MessageTypes.SystemNotification:
            case MessageTypes.ServerShutdown:
                SystemNotificationEvent? note = envelope.DeserializePayload<SystemNotificationEvent>();
                if (note is not null)
                {
                    ShowToast(note.Message, note.Severity);
                }
                break;
        }
    }

    private void OnTcpDisconnected(string reason)
    {
        Application.Current?.Dispatcher.BeginInvoke(async () =>
        {
            IsConnected = false;
            _heartbeatTimer.Stop();
            _lastPingMs = null;
            OnPropertyChanged(nameof(PingDisplayText));

            // In Internet WebSocket mode during an active match, attempt seamless automatic session resume!
            if (_settings.ConnectionMode == ConnectionMode.InternetWebSocket &&
                CurrentScreen == ClientScreen.Gameplay &&
                !string.IsNullOrEmpty(_sessionToken) &&
                !_isReconnecting)
            {
                bool resumed = await TryAutoReconnectGameplayAsync();
                if (resumed)
                {
                    return;
                }
            }

            _countdownTimer.Stop();
            Gameplay.Reset();
            CurrentRoom = null;
            _currentUserId = null;
            _sessionToken = null;
            CurrentUsername = string.Empty;

            if (CurrentScreen != ClientScreen.Splash)
            {
                CurrentScreen = ClientScreen.Login;
                SetStatus(reason, isError: true);
                ShowToast(reason, "Danger");
            }
        });
    }

    private async Task<bool> TryAutoReconnectGameplayAsync()
    {
        _isReconnecting = true;
        try
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                ShowToast($"Mất kết nối mạng! Đang tự động kết nối lại ({attempt}/3)...", "Warning");
                await Task.Delay(2000);

                try
                {
                    await _tcpClient.ConnectAsync(_settings);
                    ResumeSessionResponse res = await _tcpClient.SendRequestAsync<ResumeSessionRequest, ResumeSessionResponse>(
                        MessageTypes.ResumeSessionRequest,
                        new ResumeSessionRequest { SessionToken = _sessionToken! });

                    if (res.Success && res.GameState is not null)
                    {
                        IsConnected = true;
                        _heartbeatTimer.Start();
                        if (res.Room is not null) CurrentRoom = res.Room;
                        Gameplay.ApplySnapshot(res.GameState);
                        ShowToast("Đã tự động kết nối lại trận đấu thành công!", "Success");
                        return true;
                    }
                }
                catch
                {
                    // Retry next attempt
                }
            }

            return false;
        }
        finally
        {
            _isReconnecting = false;
        }
    }

    public void ShowToast(string message, string severity = "Info")
    {
        ToastSeverity = severity;
        ToastMessage = message;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void SetStatus(string message, bool isError)
    {
        StatusIsError = isError;
        StatusMessage = message;
    }

    private void ClearStatus()
    {
        StatusMessage = string.Empty;
        StatusIsError = false;
    }

    public async ValueTask DisposeAsync()
    {
        _countdownTimer.Stop();
        _toastTimer.Stop();
        _heartbeatTimer.Stop();
        _audioService.Dispose();
        await _tcpClient.DisposeAsync();
    }
}
