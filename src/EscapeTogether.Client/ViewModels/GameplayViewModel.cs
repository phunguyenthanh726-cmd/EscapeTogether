using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using EscapeTogether.Client.Mvvm;
using EscapeTogether.Client.Services;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Client.ViewModels;

/// <summary>
/// ViewModel governing the active Gameplay screen (both Scientist Sector A & Operator Sector B),
/// hotspot interactions, puzzle interaction overlay, inventory inspection overlay, and countdown sync.
/// All game state is received from and validated by the authoritative Server.
/// </summary>
public sealed class GameplayViewModel : ObservableObject
{
    private readonly IGameTransportClient _tcpClient;
    private readonly AudioService _audio;
    private readonly Action<string, string> _showToast;

    private GameStateSnapshotDto? _snapshot;
    private DateTime _deadlineUtc;
    private int _remainingSeconds;
    private bool _warningPlayed;

    // Active Object / Puzzle Interaction Dialog state
    private InteractObjectResponse? _activeObject;
    private string _puzzleAnswerInput = string.Empty;
    private string _dialogFeedback = string.Empty;
    private bool _dialogFeedbackIsError;

    // Interactive Puzzle Helper Controls
    private bool _breakerA;
    private bool _breakerB;
    private bool _breakerC;
    private bool _breakerD;
    private double _radioFrequencyMHz = 104.0;
    private string _selectedRadioBand = "ALPHA";
    private readonly List<string> _chemicalSequence = [];

    // Inventory Selection & Inspection Dialog
    private InventorySlotViewModel? _selectedInventorySlot;
    private InventoryItemDto? _inspectedItem;

    public GameplayViewModel(
        IGameTransportClient tcpClient,
        AudioService audio,
        Action<string, string> showToast)
    {
        _tcpClient = tcpClient;
        _audio = audio;
        _showToast = showToast;

        InteractHotspotCommand = new AsyncRelayCommand(p => InteractObjectAsync(p as string));
        CloseObjectDialogCommand = new RelayCommand(CloseObjectDialog);
        CollectItemCommand = new AsyncRelayCommand(CollectCurrentItemAsync);
        UseRequiredItemCommand = new AsyncRelayCommand(UseMatchingItemOnActiveObjectAsync);
        SubmitPuzzleCommand = new AsyncRelayCommand(SubmitCurrentPuzzleAsync);
        RequestHintCommand = new AsyncRelayCommand(p => RequestHintAsync(p as string));

        SelectInventorySlotCommand = new RelayCommand(p => SelectInventorySlot(p as InventorySlotViewModel));
        InspectInventorySlotCommand = new AsyncRelayCommand(p => InspectItemAsync(p as InventorySlotViewModel));
        CloseInspectDialogCommand = new RelayCommand(() => InspectedItem = null);

        // Specialized Puzzle Control Commands
        KeypadAppendCommand = new RelayCommand(p => AppendKeypadDigit(p?.ToString() ?? string.Empty));
        KeypadClearCommand = new RelayCommand(() => PuzzleAnswerInput = string.Empty);
        KeypadBackspaceCommand = new RelayCommand(() =>
        {
            if (PuzzleAnswerInput.Length > 0)
            {
                PuzzleAnswerInput = PuzzleAnswerInput[..^1];
            }
        });

        ToggleBreakerCommand = new RelayCommand(p => ToggleBreaker(p?.ToString() ?? string.Empty));
        AddChemicalCommand = new RelayCommand(p => AddChemicalCode(p?.ToString() ?? string.Empty));
        ResetChemicalCommand = new RelayCommand(ResetChemicalMixer);
        AdjustRadioFreqCommand = new RelayCommand(p => AdjustRadioFrequency(p?.ToString() ?? "0"));
        SelectRadioBandCommand = new RelayCommand(p => SelectRadioBand(p?.ToString() ?? "ALPHA"));
    }

    public ObservableCollection<HotspotItemViewModel> Hotspots { get; } = [];
    public ObservableCollection<InventorySlotViewModel> Inventory { get; } = [];
    public ObservableCollection<PuzzleStatusDto> Puzzles { get; } = [];

    public ICommand InteractHotspotCommand { get; }
    public ICommand CloseObjectDialogCommand { get; }
    public ICommand CollectItemCommand { get; }
    public ICommand UseRequiredItemCommand { get; }
    public ICommand SubmitPuzzleCommand { get; }
    public ICommand RequestHintCommand { get; }
    public ICommand SelectInventorySlotCommand { get; }
    public ICommand InspectInventorySlotCommand { get; }
    public ICommand CloseInspectDialogCommand { get; }
    public ICommand KeypadAppendCommand { get; }
    public ICommand KeypadClearCommand { get; }
    public ICommand KeypadBackspaceCommand { get; }
    public ICommand ToggleBreakerCommand { get; }
    public ICommand AddChemicalCommand { get; }
    public ICommand ResetChemicalCommand { get; }
    public ICommand AdjustRadioFreqCommand { get; }
    public ICommand SelectRadioBandCommand { get; }

    public GameStateSnapshotDto? Snapshot
    {
        get => _snapshot;
        private set
        {
            SetProperty(ref _snapshot, value);
            OnPropertyChanged(nameof(RoomTitle));
            OnPropertyChanged(nameof(RoomArtworkPath));
            OnPropertyChanged(nameof(RoleDisplay));
            OnPropertyChanged(nameof(IsScientist));
            OnPropertyChanged(nameof(PartnerUsername));
            OnPropertyChanged(nameof(PartnerConnected));
            OnPropertyChanged(nameof(ProgressText));
            OnPropertyChanged(nameof(HintCountText));
            OnPropertyChanged(nameof(RoomCode));
            OnPropertyChanged(nameof(DualOverrideStatusText));
        }
    }

    public string RoomCode => _snapshot?.RoomCode ?? string.Empty;
    public string RoomTitle => _snapshot?.RoomTitle ?? "Escape Together – The Forgotten Lab";
    public string RoomArtworkPath => _snapshot?.YourRole == PlayerRole.Operator ? "operator_room.jpg" : "scientist_room.jpg";
    public bool IsScientist => _snapshot?.YourRole == PlayerRole.Scientist;
    public string RoleDisplay => _snapshot?.YourRole == PlayerRole.Scientist ? "SCIENTIST • KHU A" : "OPERATOR • KHU B";
    public string PartnerUsername => _snapshot?.PartnerUsername ?? "...";
    public bool PartnerConnected => _snapshot?.PartnerConnected ?? false;
    public string ProgressText => $"{_snapshot?.SolvedPuzzleCount ?? 0} / {_snapshot?.TotalPuzzles ?? 7} Câu đố";
    public string HintCountText => $"Gợi ý ({_snapshot?.HintCount ?? 0})";

    public string DualOverrideStatusText
    {
        get
        {
            if (_snapshot is null) return string.Empty;
            string sci = _snapshot.FinalScientistConfirmed ? "✓ Chốt A (Scientist): ĐÃ KÍCH HOẠT" : "○ Chốt A (Scientist): Chưa kích hoạt";
            string op = _snapshot.FinalOperatorConfirmed ? "✓ Chốt B (Operator): ĐÃ KÍCH HOẠT" : "○ Chốt B (Operator): Chưa kích hoạt";
            return $"{sci}   |   {op}";
        }
    }

    public int RemainingSeconds
    {
        get => _remainingSeconds;
        private set
        {
            if (SetProperty(ref _remainingSeconds, Math.Max(0, value)))
            {
                OnPropertyChanged(nameof(IsTimerWarning));
                OnPropertyChanged(nameof(IsTimerCritical));
            }
        }
    }

    public bool IsTimerWarning => _remainingSeconds is <= 300 and > 60;
    public bool IsTimerCritical => _remainingSeconds <= 60;

    public InteractObjectResponse? ActiveObject
    {
        get => _activeObject;
        private set
        {
            SetProperty(ref _activeObject, value);
            OnPropertyChanged(nameof(IsObjectDialogOpen));
            OnPropertyChanged(nameof(IsKeypadPuzzle));
            OnPropertyChanged(nameof(IsBreakerPuzzle));
            OnPropertyChanged(nameof(IsChemicalPuzzle));
            OnPropertyChanged(nameof(IsRadioPuzzle));
            OnPropertyChanged(nameof(IsTextInputPuzzle));
            OnPropertyChanged(nameof(CanUseRequiredItemNow));
            OnPropertyChanged(nameof(RequiredItemPromptText));
        }
    }

    public bool IsObjectDialogOpen => _activeObject is not null;
    public bool IsKeypadPuzzle => _activeObject is { CanSubmitPuzzle: true, InteractionKind: PuzzleInteractionKind.Keypad };
    public bool IsBreakerPuzzle => _activeObject is { CanSubmitPuzzle: true, InteractionKind: PuzzleInteractionKind.BreakerSwitches };
    public bool IsChemicalPuzzle => _activeObject is { CanSubmitPuzzle: true, InteractionKind: PuzzleInteractionKind.ChemicalMixer };
    public bool IsRadioPuzzle => _activeObject is { CanSubmitPuzzle: true, InteractionKind: PuzzleInteractionKind.RadioFrequency };
    public bool IsTextInputPuzzle => _activeObject is
    {
        CanSubmitPuzzle: true,
        InteractionKind: PuzzleInteractionKind.TextPassword
            or PuzzleInteractionKind.DocumentDecrypt
            or PuzzleInteractionKind.DualOverride
    };

    public bool CanUseRequiredItemNow =>
        _activeObject is { IsLocked: false, ItemInstalled: false, RequiredItemId: not null } &&
        Inventory.Any(i => string.Equals(i.Id, _activeObject.RequiredItemId, StringComparison.OrdinalIgnoreCase));

    public string RequiredItemPromptText
    {
        get
        {
            if (_activeObject is null || _activeObject.IsLocked || _activeObject.ItemInstalled || _activeObject.RequiredItemId is null)
            {
                return string.Empty;
            }

            return CanUseRequiredItemNow
                ? $"Nhấn để lắp '{_activeObject.RequiredItemName}' từ kho đồ vào đây."
                : $"Yêu cầu vật phẩm: '{_activeObject.RequiredItemName}' (chưa có trong kho đồ).";
        }
    }

    public string PuzzleAnswerInput
    {
        get => _puzzleAnswerInput;
        set => SetProperty(ref _puzzleAnswerInput, value);
    }

    public string DialogFeedback
    {
        get => _dialogFeedback;
        private set => SetProperty(ref _dialogFeedback, value);
    }

    public bool DialogFeedbackIsError
    {
        get => _dialogFeedbackIsError;
        private set => SetProperty(ref _dialogFeedbackIsError, value);
    }

    public bool BreakerA { get => _breakerA; set { SetProperty(ref _breakerA, value); SyncBreakerAnswer(); } }
    public bool BreakerB { get => _breakerB; set { SetProperty(ref _breakerB, value); SyncBreakerAnswer(); } }
    public bool BreakerC { get => _breakerC; set { SetProperty(ref _breakerC, value); SyncBreakerAnswer(); } }
    public bool BreakerD { get => _breakerD; set { SetProperty(ref _breakerD, value); SyncBreakerAnswer(); } }

    public string RadioFrequencyText => $"{_radioFrequencyMHz.ToString("0.0", CultureInfo.InvariantCulture)} MHz";
    public string SelectedRadioBand
    {
        get => _selectedRadioBand;
        private set
        {
            SetProperty(ref _selectedRadioBand, value);
            SyncRadioAnswer();
        }
    }

    public InventorySlotViewModel? SelectedInventorySlot
    {
        get => _selectedInventorySlot;
        private set
        {
            if (_selectedInventorySlot is not null) _selectedInventorySlot.IsSelected = false;
            SetProperty(ref _selectedInventorySlot, value);
            if (_selectedInventorySlot is not null) _selectedInventorySlot.IsSelected = true;
            OnPropertyChanged(nameof(SelectedInventoryBanner));
        }
    }

    public string SelectedInventoryBanner =>
        _selectedInventorySlot is null
            ? "Nhấn vào vật phẩm để xem chi tiết hoặc chọn sử dụng lên thiết bị."
            : $"Đang chọn: {_selectedInventorySlot.Name} — Nhấn vào thiết bị mục tiêu để sử dụng.";

    public InventoryItemDto? InspectedItem
    {
        get => _inspectedItem;
        private set
        {
            SetProperty(ref _inspectedItem, value);
            OnPropertyChanged(nameof(IsInspectDialogOpen));
        }
    }

    public bool IsInspectDialogOpen => _inspectedItem is not null;

    public void ApplySnapshot(GameStateSnapshotDto snapshot)
    {
        Snapshot = snapshot;
        _deadlineUtc = snapshot.DeadlineUtc;
        RemainingSeconds = snapshot.RemainingSeconds;

        Hotspots.Clear();
        foreach (RoomObjectDto obj in snapshot.Objects)
        {
            Hotspots.Add(new HotspotItemViewModel(obj));
        }

        string? previouslySelectedId = SelectedInventorySlot?.Id;
        Inventory.Clear();
        InventorySlotViewModel? restoredSelection = null;
        foreach (InventoryItemDto item in snapshot.Inventory)
        {
            var slot = new InventorySlotViewModel(item);
            if (item.Id == previouslySelectedId)
            {
                restoredSelection = slot;
            }
            Inventory.Add(slot);
        }
        SelectedInventorySlot = restoredSelection;

        Puzzles.Clear();
        foreach (PuzzleStatusDto p in snapshot.Puzzles)
        {
            Puzzles.Add(p);
        }

        OnPropertyChanged(nameof(CanUseRequiredItemNow));
        OnPropertyChanged(nameof(RequiredItemPromptText));
    }

    public void ApplyTimerSync(TimerSyncEvent sync)
    {
        _deadlineUtc = sync.DeadlineUtc;
        RemainingSeconds = sync.RemainingSeconds;
        CheckLowTimeWarning();
    }

    public void TickLocalCountdown()
    {
        if (_snapshot is null || _snapshot.State != RoomState.Playing)
        {
            return;
        }

        int secs = Math.Max(0, (int)Math.Ceiling((_deadlineUtc - DateTime.UtcNow).TotalSeconds));
        RemainingSeconds = secs;
        CheckLowTimeWarning();
    }

    public void Reset()
    {
        Snapshot = null;
        ActiveObject = null;
        InspectedItem = null;
        SelectedInventorySlot = null;
        Hotspots.Clear();
        Inventory.Clear();
        Puzzles.Clear();
        _warningPlayed = false;
    }

    private void CheckLowTimeWarning()
    {
        if (!_warningPlayed && RemainingSeconds is <= 60 and > 0)
        {
            _warningPlayed = true;
            _audio.PlayWarning();
            _showToast("CẢNH BÁO: Nguồn điện dự phòng chỉ còn dưới 1 phút!", "Warning");
        }
    }

    private async Task InteractObjectAsync(string? objectId)
    {
        if (string.IsNullOrWhiteSpace(objectId)) return;
        _audio.PlayInteract();

        // If the player selected an inventory item whose target matches this hotspot, attempt using it right away.
        if (SelectedInventorySlot is not null &&
            string.Equals(SelectedInventorySlot.TargetObjectId, objectId, StringComparison.OrdinalIgnoreCase))
        {
            await UseItemDirectAsync(SelectedInventorySlot.Id, objectId);
        }

        try
        {
            InteractObjectResponse res = await _tcpClient.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest,
                new InteractObjectRequest { ObjectId = objectId });

            if (!res.Success)
            {
                _showToast(res.Message, "Danger");
                return;
            }

            ResetPuzzleInputsFor(res);
            ActiveObject = res;
        }
        catch (Exception ex)
        {
            _showToast($"Lỗi tương tác đối tượng: {ex.Message}", "Danger");
        }
    }

    private async Task CollectCurrentItemAsync()
    {
        if (ActiveObject is null) return;
        try
        {
            CollectItemResponse res = await _tcpClient.SendRequestAsync<CollectItemRequest, CollectItemResponse>(
                MessageTypes.CollectItemRequest,
                new CollectItemRequest { ObjectId = ActiveObject.ObjectId });

            if (res.Success)
            {
                _audio.PlayCollect();
                DialogFeedbackIsError = false;
                DialogFeedback = res.Message;
                _showToast(res.Message, "Success");
                await RefreshActiveObjectAsync();
            }
            else
            {
                DialogFeedbackIsError = true;
                DialogFeedback = res.Message;
            }
        }
        catch (Exception ex)
        {
            DialogFeedbackIsError = true;
            DialogFeedback = ex.Message;
        }
    }

    private async Task UseMatchingItemOnActiveObjectAsync()
    {
        if (ActiveObject?.RequiredItemId is null) return;
        await UseItemDirectAsync(ActiveObject.RequiredItemId, ActiveObject.ObjectId);
        await RefreshActiveObjectAsync();
    }

    private async Task UseItemDirectAsync(string itemId, string targetObjectId)
    {
        try
        {
            UseItemResponse res = await _tcpClient.SendRequestAsync<UseItemRequest, UseItemResponse>(
                MessageTypes.UseItemRequest,
                new UseItemRequest { ItemId = itemId, TargetObjectId = targetObjectId });

            if (res.Success)
            {
                _audio.PlayCollect();
                SelectedInventorySlot = null;
                DialogFeedbackIsError = false;
                DialogFeedback = res.Message;
                _showToast(res.Message, "Success");
            }
            else
            {
                _audio.PlayPuzzleFail();
                DialogFeedbackIsError = true;
                DialogFeedback = res.Message;
                _showToast(res.Message, "Warning");
            }
        }
        catch (Exception ex)
        {
            _showToast(ex.Message, "Danger");
        }
    }

    private async Task SubmitCurrentPuzzleAsync()
    {
        if (ActiveObject?.PuzzleId is null) return;
        if (string.IsNullOrWhiteSpace(PuzzleAnswerInput))
        {
            DialogFeedbackIsError = true;
            DialogFeedback = "Vui lòng nhập hoặc chọn đáp án trước khi gửi.";
            return;
        }

        try
        {
            SubmitPuzzleResponse res = await _tcpClient.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest,
                new SubmitPuzzleRequest
                {
                    PuzzleId = ActiveObject.PuzzleId,
                    Answer = PuzzleAnswerInput.Trim()
                });

            if (!res.Success)
            {
                _audio.PlayPuzzleFail();
                DialogFeedbackIsError = true;
                DialogFeedback = res.Message;
                return;
            }

            if (!res.IsCorrect)
            {
                _audio.PlayPuzzleFail();
                DialogFeedbackIsError = true;
                DialogFeedback = res.Message;
                return;
            }

            _audio.PlayPuzzleSuccess();
            DialogFeedbackIsError = false;
            DialogFeedback = res.Message;
            await RefreshActiveObjectAsync();
        }
        catch (Exception ex)
        {
            DialogFeedbackIsError = true;
            DialogFeedback = ex.Message;
        }
    }

    private async Task RequestHintAsync(string? puzzleId)
    {
        _audio.PlayClick();
        try
        {
            RequestHintResponse res = await _tcpClient.SendRequestAsync<RequestHintRequest, RequestHintResponse>(
                MessageTypes.RequestHintRequest,
                new RequestHintRequest { PuzzleId = puzzleId ?? ActiveObject?.PuzzleId });

            if (!res.Success)
            {
                _showToast(res.Message, "Warning");
            }
        }
        catch (Exception ex)
        {
            _showToast($"Không thể lấy gợi ý: {ex.Message}", "Danger");
        }
    }

    private void SelectInventorySlot(InventorySlotViewModel? slot)
    {
        _audio.PlayClick();
        if (slot is null) return;
        SelectedInventorySlot = SelectedInventorySlot == slot ? null : slot;
    }

    private async Task InspectItemAsync(InventorySlotViewModel? slot)
    {
        if (slot is null) return;
        _audio.PlayInteract();
        SelectedInventorySlot = slot;

        try
        {
            InspectItemResponse res = await _tcpClient.SendRequestAsync<InspectItemRequest, InspectItemResponse>(
                MessageTypes.InspectItemRequest,
                new InspectItemRequest { ItemId = slot.Id });

            if (res.Success && res.Item is not null)
            {
                InspectedItem = res.Item;
            }
            else
            {
                _showToast(res.Message, "Warning");
            }
        }
        catch (Exception ex)
        {
            _showToast(ex.Message, "Danger");
        }
    }

    private async Task RefreshActiveObjectAsync()
    {
        if (ActiveObject is null) return;
        try
        {
            InteractObjectResponse updated = await _tcpClient.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest,
                new InteractObjectRequest { ObjectId = ActiveObject.ObjectId });
            if (updated.Success)
            {
                ActiveObject = updated;
            }
        }
        catch { }
    }

    private void CloseObjectDialog()
    {
        _audio.PlayClick();
        ActiveObject = null;
        DialogFeedback = string.Empty;
    }

    private void ResetPuzzleInputsFor(InteractObjectResponse obj)
    {
        DialogFeedback = string.Empty;
        DialogFeedbackIsError = false;
        PuzzleAnswerInput = string.Empty;
        _breakerA = _breakerB = _breakerC = _breakerD = false;
        OnPropertyChanged(nameof(BreakerA));
        OnPropertyChanged(nameof(BreakerB));
        OnPropertyChanged(nameof(BreakerC));
        OnPropertyChanged(nameof(BreakerD));
        _chemicalSequence.Clear();
        _radioFrequencyMHz = 104.0;
        _selectedRadioBand = "ALPHA";
        OnPropertyChanged(nameof(RadioFrequencyText));
        OnPropertyChanged(nameof(SelectedRadioBand));

        if (obj.InteractionKind == PuzzleInteractionKind.BreakerSwitches)
        {
            SyncBreakerAnswer();
        }
        else if (obj.InteractionKind == PuzzleInteractionKind.RadioFrequency)
        {
            SyncRadioAnswer();
        }
    }

    private void AppendKeypadDigit(string digit)
    {
        _audio.PlayClick();
        if (PuzzleAnswerInput.Length < 8)
        {
            PuzzleAnswerInput += digit;
        }
    }

    private void ToggleBreaker(string key)
    {
        _audio.PlayClick();
        switch (key)
        {
            case "A": BreakerA = !BreakerA; break;
            case "B": BreakerB = !BreakerB; break;
            case "C": BreakerC = !BreakerC; break;
            case "D": BreakerD = !BreakerD; break;
        }
    }

    private void SyncBreakerAnswer()
    {
        PuzzleAnswerInput =
            $"{(BreakerA ? "1" : "0")}{(BreakerB ? "1" : "0")}{(BreakerC ? "1" : "0")}{(BreakerD ? "1" : "0")}";
    }

    private void AddChemicalCode(string code)
    {
        _audio.PlayClick();
        if (_chemicalSequence.Count >= 3 || string.IsNullOrWhiteSpace(code))
        {
            return;
        }

        _chemicalSequence.Add(code);
        PuzzleAnswerInput = string.Join("-", _chemicalSequence);
    }

    private void ResetChemicalMixer()
    {
        _audio.PlayClick();
        _chemicalSequence.Clear();
        PuzzleAnswerInput = string.Empty;
    }

    private void AdjustRadioFrequency(string deltaStr)
    {
        _audio.PlayClick();
        if (double.TryParse(deltaStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double delta))
        {
            _radioFrequencyMHz = Math.Round(Math.Clamp(_radioFrequencyMHz + delta, 100.0, 115.0), 1);
            OnPropertyChanged(nameof(RadioFrequencyText));
            SyncRadioAnswer();
        }
    }

    private void SelectRadioBand(string band)
    {
        _audio.PlayClick();
        SelectedRadioBand = band;
    }

    private void SyncRadioAnswer()
    {
        PuzzleAnswerInput = $"{_radioFrequencyMHz.ToString("0.0", CultureInfo.InvariantCulture)}-{_selectedRadioBand}";
    }
}
