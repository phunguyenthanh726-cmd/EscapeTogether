using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Server.Game;

public sealed class PuzzleSubmissionOutcome
{
    public bool Success { get; init; }
    public bool IsCorrect { get; init; }
    public bool PuzzleCompleted { get; init; }
    public bool MatchWon { get; init; }
    public string Message { get; init; } = string.Empty;
    public PuzzleSolvedEvent? SolvedEvent { get; init; }
    public List<ObjectUnlockedEvent> UnlockedEvents { get; init; } = [];
    public string? BroadcastNotification { get; init; }
}

public sealed class ItemUseOutcome
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool ItemConsumed { get; init; }
    public string? RevealedClue { get; init; }
    public string? CrossRoomNotification { get; init; }
}

public sealed class HintRequestOutcome
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? PuzzleId { get; init; }
    public string? PuzzleTitle { get; init; }
    public int HintLevel { get; init; }
    public string? HintText { get; init; }
    public int TotalHintsUsed { get; init; }
}

/// <summary>
/// Server-authoritative game state machine for a single active match.
/// Caller (GameRoom) MUST hold room.SyncRoot when invoking methods on this engine.
/// </summary>
public sealed class GameSessionEngine
{
    private readonly HashSet<string> _unlockedObjects = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _collectedObjects = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _installedObjects = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _solvedPuzzles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _puzzleHintsRevealed = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<PlayerRole, List<string>> _inventories = new()
    {
        [PlayerRole.Scientist] = [],
        [PlayerRole.Operator] = []
    };

    public GameSessionEngine(
        string roomCode,
        int scientistUserId,
        string scientistUsername,
        int operatorUserId,
        string operatorUsername,
        int durationSeconds)
    {
        RoomCode = roomCode;
        ScientistUserId = scientistUserId;
        ScientistUsername = scientistUsername;
        OperatorUserId = operatorUserId;
        OperatorUsername = operatorUsername;

        StartedAtUtc = DateTime.UtcNow;
        DeadlineUtc = StartedAtUtc.AddSeconds(Math.Max(1, durationSeconds));
        State = RoomState.Playing;

        foreach (ServerObjectDefinition obj in LabContentCatalog.Objects)
        {
            if (obj.StartsUnlocked)
            {
                _unlockedObjects.Add(obj.Id);
            }
        }

        foreach (ServerPuzzleDefinition puzzle in LabContentCatalog.Puzzles)
        {
            _puzzleHintsRevealed[puzzle.Id] = 0;
        }
    }

    public string RoomCode { get; }
    public int ScientistUserId { get; }
    public string ScientistUsername { get; }
    public int OperatorUserId { get; }
    public string OperatorUsername { get; }

    public DateTime StartedAtUtc { get; }
    public DateTime DeadlineUtc { get; }
    public DateTime? EndedAtUtc { get; private set; }
    public RoomState State { get; private set; }
    public int HintCount { get; private set; }
    public bool FinalScientistConfirmed { get; private set; }
    public bool FinalOperatorConfirmed { get; private set; }

    public int SolvedPuzzleCount => _solvedPuzzles.Count;
    public bool IsActive => State == RoomState.Playing;

    public int GetRemainingSeconds()
    {
        if (State != RoomState.Playing)
        {
            return 0;
        }

        double seconds = (DeadlineUtc - DateTime.UtcNow).TotalSeconds;
        return Math.Max(0, (int)Math.Ceiling(seconds));
    }

    public int GetElapsedSeconds()
    {
        DateTime end = EndedAtUtc ?? DateTime.UtcNow;
        return Math.Max(0, (int)Math.Round((end - StartedAtUtc).TotalSeconds));
    }

    public bool IsPuzzleUnlocked(string puzzleId)
    {
        if (!LabContentCatalog.PuzzlesById.TryGetValue(puzzleId, out ServerPuzzleDefinition? puzzle))
        {
            return false;
        }

        return puzzle.Prerequisites.All(pre => _solvedPuzzles.Contains(pre));
    }

    public bool IsPuzzleSolved(string puzzleId) => _solvedPuzzles.Contains(puzzleId);

    public GameStateSnapshotDto BuildSnapshotFor(PlayerRole role, bool partnerConnected)
    {
        if (role != PlayerRole.Scientist && role != PlayerRole.Operator)
        {
            throw new InvalidOperationException("Cannot build gameplay snapshot for unassigned role.");
        }

        string partnerName = role == PlayerRole.Scientist ? OperatorUsername : ScientistUsername;
        string roomTitle = role == PlayerRole.Scientist
            ? "Khu A – Phòng Thí Nghiệm Sinh Học (Scientist)"
            : "Khu B – Phòng Điều Khiển An Ninh (Operator)";

        var objects = new List<RoomObjectDto>();
        foreach (ServerObjectDefinition obj in LabContentCatalog.Objects.Where(o => o.OwnerRole == role))
        {
            bool unlocked = _unlockedObjects.Contains(obj.Id);
            bool collected = _collectedObjects.Contains(obj.Id);
            bool installed = _installedObjects.Contains(obj.Id);
            bool puzzleSolved = obj.PuzzleId is not null && IsObjectPuzzleSolvedForRole(obj.PuzzleId, role);

            bool canCollect = CanCollectItemFrom(obj, unlocked, collected);
            string? collectableName = canCollect && obj.CollectableItemId is not null &&
                                      LabContentCatalog.Items.TryGetValue(obj.CollectableItemId, out ServerItemDefinition? itemDef)
                ? itemDef.Name
                : null;

            ObjectVisualState visualState;
            if (!unlocked)
            {
                visualState = ObjectVisualState.Locked;
            }
            else if (puzzleSolved || (obj.CollectableItemId is not null && collected && obj.PuzzleId is null))
            {
                visualState = ObjectVisualState.Solved;
            }
            else if (obj.PuzzleId is not null || canCollect || (obj.RequiredItemId is not null && !installed))
            {
                visualState = ObjectVisualState.Interactive;
            }
            else
            {
                visualState = ObjectVisualState.Available;
            }

            objects.Add(new RoomObjectDto
            {
                Id = obj.Id,
                Name = obj.Name,
                ShortLabel = obj.ShortLabel,
                VisualState = visualState,
                X = obj.X,
                Y = obj.Y,
                Width = obj.Width,
                Height = obj.Height,
                PuzzleId = obj.PuzzleId,
                InteractionKind = obj.InteractionKind,
                CanCollectItem = canCollect,
                CollectableItemName = collectableName,
                RequiresItemId = obj.RequiredItemId,
                ItemInstalled = installed
            });
        }

        var inventory = new List<InventoryItemDto>();
        foreach (string itemId in _inventories[role])
        {
            if (LabContentCatalog.Items.TryGetValue(itemId, out ServerItemDefinition? def))
            {
                inventory.Add(ToInventoryDto(def));
            }
        }

        var puzzles = LabContentCatalog.Puzzles
            .OrderBy(p => p.OrderIndex)
            .Select(p => new PuzzleStatusDto
            {
                PuzzleId = p.Id,
                OrderIndex = p.OrderIndex,
                Title = p.Title,
                IsUnlocked = IsPuzzleUnlocked(p.Id),
                IsSolved = _solvedPuzzles.Contains(p.Id),
                HintsRevealed = _puzzleHintsRevealed[p.Id],
                MaxHints = p.Hints.Length
            })
            .ToList();

        return new GameStateSnapshotDto
        {
            RoomCode = RoomCode,
            State = State,
            YourRole = role,
            RoomTitle = roomTitle,
            PartnerUsername = partnerName,
            PartnerConnected = partnerConnected,
            StartedAtUtc = StartedAtUtc,
            DeadlineUtc = DeadlineUtc,
            RemainingSeconds = GetRemainingSeconds(),
            TotalPuzzles = LabContentCatalog.Puzzles.Count,
            SolvedPuzzleCount = _solvedPuzzles.Count,
            HintCount = HintCount,
            FinalScientistConfirmed = FinalScientistConfirmed,
            FinalOperatorConfirmed = FinalOperatorConfirmed,
            Objects = objects,
            Inventory = inventory,
            Puzzles = puzzles
        };
    }

    public InteractObjectResponse InteractObject(PlayerRole role, string objectId)
    {
        if (State != RoomState.Playing)
        {
            return new InteractObjectResponse
            {
                Success = false,
                ObjectId = objectId,
                Message = "Trận đấu đã kết thúc, không thể tiếp tục tương tác."
            };
        }

        if (!LabContentCatalog.ObjectsById.TryGetValue(objectId, out ServerObjectDefinition? obj))
        {
            return new InteractObjectResponse
            {
                Success = false,
                ObjectId = objectId,
                Message = "Không tìm thấy đối tượng yêu cầu."
            };
        }

        // Strict room/role isolation: prevent inspecting the other room's private clues.
        if (obj.OwnerRole != role)
        {
            return new InteractObjectResponse
            {
                Success = false,
                ObjectId = objectId,
                Message = "Bạn không có quyền truy cập đối tượng thuộc phòng của người chơi kia."
            };
        }

        bool unlocked = _unlockedObjects.Contains(obj.Id);
        bool collected = _collectedObjects.Contains(obj.Id);
        bool installed = _installedObjects.Contains(obj.Id);
        bool puzzleSolved = obj.PuzzleId is not null && IsObjectPuzzleSolvedForRole(obj.PuzzleId, role);
        bool canCollect = CanCollectItemFrom(obj, unlocked, collected);

        string description;
        string? clueText = null;

        if (!unlocked)
        {
            description = obj.LockedDescription;
        }
        else if (puzzleSolved && !string.IsNullOrEmpty(obj.SolvedDescription))
        {
            description = obj.SolvedDescription;
            clueText = obj.ClueText;
        }
        else if (obj.CollectableItemId is not null && collected && obj.PuzzleId is null && !string.IsNullOrEmpty(obj.SolvedDescription))
        {
            description = obj.SolvedDescription;
        }
        else
        {
            description = obj.AvailableDescription;
            clueText = installed && !string.IsNullOrEmpty(obj.ClueTextAfterItemUsed)
                ? obj.ClueTextAfterItemUsed
                : obj.ClueText;
        }

        bool canSubmitPuzzle = unlocked &&
                               obj.PuzzleId is not null &&
                               !puzzleSolved &&
                               IsPuzzleUnlocked(obj.PuzzleId) &&
                               (obj.RequiredItemId is null || installed);

        string? requiredItemName = obj.RequiredItemId is not null &&
                                   LabContentCatalog.Items.TryGetValue(obj.RequiredItemId, out ServerItemDefinition? reqItem)
            ? reqItem.Name
            : null;

        string? collectableName = canCollect && obj.CollectableItemId is not null &&
                                  LabContentCatalog.Items.TryGetValue(obj.CollectableItemId, out ServerItemDefinition? colItem)
            ? colItem.Name
            : null;

        return new InteractObjectResponse
        {
            Success = true,
            Message = "OK",
            ObjectId = obj.Id,
            Title = obj.Name,
            Description = description,
            ClueText = clueText,
            IsLocked = !unlocked,
            CanCollectItem = canCollect,
            CollectableItemId = canCollect ? obj.CollectableItemId : null,
            CollectableItemName = collectableName,
            CanSubmitPuzzle = canSubmitPuzzle,
            PuzzleId = obj.PuzzleId,
            InteractionKind = obj.InteractionKind,
            InputPrompt = obj.InputPrompt,
            InputFormatHint = obj.InputFormatHint,
            RequiredItemId = obj.RequiredItemId,
            RequiredItemName = requiredItemName,
            ItemInstalled = installed,
            PuzzleSolved = puzzleSolved
        };
    }

    public CollectItemResponse CollectItem(PlayerRole role, string objectId)
    {
        if (State != RoomState.Playing)
        {
            return new CollectItemResponse { Success = false, Message = "Trận đấu đã kết thúc." };
        }

        if (!LabContentCatalog.ObjectsById.TryGetValue(objectId, out ServerObjectDefinition? obj) ||
            obj.OwnerRole != role)
        {
            return new CollectItemResponse { Success = false, Message = "Không thể thu thập vật phẩm từ đối tượng này." };
        }

        if (!_unlockedObjects.Contains(obj.Id))
        {
            return new CollectItemResponse { Success = false, Message = "Đối tượng đang bị khóa." };
        }

        if (obj.CollectableItemId is null ||
            !LabContentCatalog.Items.TryGetValue(obj.CollectableItemId, out ServerItemDefinition? itemDef))
        {
            return new CollectItemResponse { Success = false, Message = "Đối tượng này không có vật phẩm để thu thập." };
        }

        if (obj.CollectRequiresPuzzleSolved && (obj.PuzzleId is null || !_solvedPuzzles.Contains(obj.PuzzleId)))
        {
            return new CollectItemResponse { Success = false, Message = "Bạn cần giải khóa đối tượng này trước khi lấy vật phẩm." };
        }

        if (_collectedObjects.Contains(obj.Id) || _inventories[role].Contains(itemDef.Id))
        {
            return new CollectItemResponse { Success = false, Message = "Vật phẩm này đã được thu thập trước đó." };
        }

        _collectedObjects.Add(obj.Id);
        _inventories[role].Add(itemDef.Id);

        return new CollectItemResponse
        {
            Success = true,
            Message = $"Đã thu thập: {itemDef.Name}.",
            CollectedItem = ToInventoryDto(itemDef)
        };
    }

    public InspectItemResponse InspectItem(PlayerRole role, string itemId)
    {
        if (State != RoomState.Playing)
        {
            return new InspectItemResponse { Success = false, Message = "Trận đấu đã kết thúc." };
        }

        if (!_inventories[role].Contains(itemId) ||
            !LabContentCatalog.Items.TryGetValue(itemId, out ServerItemDefinition? itemDef))
        {
            return new InspectItemResponse { Success = false, Message = "Bạn không sở hữu vật phẩm này trong kho đồ." };
        }

        return new InspectItemResponse
        {
            Success = true,
            Message = "OK",
            Item = ToInventoryDto(itemDef)
        };
    }

    public ItemUseOutcome UseItem(PlayerRole role, string itemId, string targetObjectId)
    {
        if (State != RoomState.Playing)
        {
            return new ItemUseOutcome { Success = false, Message = "Trận đấu đã kết thúc." };
        }

        if (!_inventories[role].Contains(itemId) ||
            !LabContentCatalog.Items.TryGetValue(itemId, out ServerItemDefinition? itemDef))
        {
            return new ItemUseOutcome { Success = false, Message = "Bạn không sở hữu vật phẩm này." };
        }

        if (!LabContentCatalog.ObjectsById.TryGetValue(targetObjectId, out ServerObjectDefinition? targetObj) ||
            targetObj.OwnerRole != role)
        {
            return new ItemUseOutcome { Success = false, Message = "Không thể sử dụng vật phẩm lên đối tượng này." };
        }

        if (!_unlockedObjects.Contains(targetObj.Id))
        {
            return new ItemUseOutcome { Success = false, Message = "Đối tượng mục tiêu đang bị khóa." };
        }

        if (!string.Equals(targetObj.RequiredItemId, itemDef.Id, StringComparison.OrdinalIgnoreCase))
        {
            return new ItemUseOutcome { Success = false, Message = $"Không thể dùng '{itemDef.Name}' lên '{targetObj.Name}'." };
        }

        if (_installedObjects.Contains(targetObj.Id))
        {
            return new ItemUseOutcome { Success = false, Message = "Vật phẩm cần thiết đã được lắp vào đối tượng này." };
        }

        _installedObjects.Add(targetObj.Id);
        if (itemDef.ConsumedOnUse)
        {
            _inventories[role].Remove(itemDef.Id);
        }

        string? crossRoomNotice = targetObj.Id == LabContentCatalog.ObjOpIncidentArchive
            ? "Operator đã giải mã Báo cáo Sự cố #09! Hãy trao đổi thông tin để mở Két Bí Mật của Tiến sĩ Vance."
            : null;

        return new ItemUseOutcome
        {
            Success = true,
            Message = $"Đã sử dụng '{itemDef.Name}' lên '{targetObj.Name}' thành công!",
            ItemConsumed = itemDef.ConsumedOnUse,
            RevealedClue = targetObj.ClueTextAfterItemUsed,
            CrossRoomNotification = crossRoomNotice
        };
    }

    public PuzzleSubmissionOutcome SubmitPuzzle(PlayerRole role, string username, string puzzleId, string answer)
    {
        if (State != RoomState.Playing)
        {
            return new PuzzleSubmissionOutcome
            {
                Success = false,
                Message = "Trận đấu đã kết thúc, không thể gửi đáp án."
            };
        }

        if (!LabContentCatalog.PuzzlesById.TryGetValue(puzzleId, out ServerPuzzleDefinition? puzzle))
        {
            return new PuzzleSubmissionOutcome
            {
                Success = false,
                Message = "Mã câu đố không hợp lệ."
            };
        }

        // Enforce prerequisite dependency graph strictly on the server.
        if (!IsPuzzleUnlocked(puzzle.Id))
        {
            return new PuzzleSubmissionOutcome
            {
                Success = false,
                Message = "Chưa hoàn thành các câu đố tiên quyết để mở khóa bước này."
            };
        }

        if (_solvedPuzzles.Contains(puzzle.Id))
        {
            return new PuzzleSubmissionOutcome
            {
                Success = false,
                Message = "Câu đố này đã được giải trước đó."
            };
        }

        // Role authorization check
        if (puzzle.SolverRole != PlayerRole.None && puzzle.SolverRole != role)
        {
            return new PuzzleSubmissionOutcome
            {
                Success = false,
                Message = "Câu đố này chỉ có thể được thực hiện bởi vai trò tương ứng."
            };
        }

        // Enforce required item installation (e.g., fuse for P2, catalyst for P3, keycard archive for P6)
        if (puzzle.RequiredInstalledObjectId is not null &&
            !_installedObjects.Contains(puzzle.RequiredInstalledObjectId))
        {
            string reqMessage = puzzle.Id switch
            {
                LabContentCatalog.Puzzle2PowerRestoration =>
                    "Cần lắp Cầu chì gốm 30A (từ Hộp Dụng Cụ) vào Tủ Cầu Dao trước khi bật công tắc.",
                LabContentCatalog.Puzzle3ChemicalFormula =>
                    "Cần thu thập và lắp Ống xúc tác Azure (B3) vào Bàn Hóa Chất trước khi tổng hợp.",
                LabContentCatalog.Puzzle6SecretExperiment =>
                    "Operator cần giải mã Máy Lưu Trữ Hồ Sơ Sự Cố bằng Thẻ giải mã #09 trước khi xác thực sự thật Thí nghiệm 09.",
                _ => "Chưa hoàn tất điều kiện vật phẩm cần thiết."
            };

            return new PuzzleSubmissionOutcome
            {
                Success = false,
                Message = reqMessage
            };
        }

        // Prevent duplicate confirmation in Puzzle 7
        if (puzzle.Id == LabContentCatalog.Puzzle7FinalEscape)
        {
            if ((role == PlayerRole.Scientist && FinalScientistConfirmed) ||
                (role == PlayerRole.Operator && FinalOperatorConfirmed))
            {
                return new PuzzleSubmissionOutcome
                {
                    Success = false,
                    Message = "Bạn đã kích hoạt chốt thoát hiểm của phòng mình rồi. Đang chờ đồng đội xác nhận!"
                };
            }
        }

        bool isCorrect = LabContentCatalog.ValidateAnswer(puzzle.Id, role, answer);
        if (!isCorrect)
        {
            return new PuzzleSubmissionOutcome
            {
                Success = true,
                IsCorrect = false,
                PuzzleCompleted = false,
                Message = "Đáp án chưa chính xác. Hãy kiểm tra lại manh mối và trao đổi thêm với đồng đội!"
            };
        }

        // Special handling for Puzzle 7: dual cooperative confirmation
        if (puzzle.Id == LabContentCatalog.Puzzle7FinalEscape)
        {
            if (role == PlayerRole.Scientist)
            {
                FinalScientistConfirmed = true;
            }
            else if (role == PlayerRole.Operator)
            {
                FinalOperatorConfirmed = true;
            }

            if (!FinalScientistConfirmed || !FinalOperatorConfirmed)
            {
                string partialMsg = role == PlayerRole.Scientist
                    ? "Scientist đã kích hoạt Chốt A (OMEGA-72)! Đang chờ Operator nhập Mã Beta tại Chốt B..."
                    : "Operator đã kích hoạt Chốt B (SIGMA-48)! Đang chờ Scientist nhập Mã Alpha tại Chốt A...";

                return new PuzzleSubmissionOutcome
                {
                    Success = true,
                    IsCorrect = true,
                    PuzzleCompleted = false,
                    MatchWon = false,
                    Message = partialMsg,
                    BroadcastNotification = partialMsg
                };
            }
        }

        // Mark puzzle solved and trigger cross-room unlocks
        _solvedPuzzles.Add(puzzle.Id);
        List<ObjectUnlockedEvent> unlockedEvents = ApplyPuzzleRewardsAndUnlocks(puzzle.Id);

        bool matchWon = puzzle.Id == LabContentCatalog.Puzzle7FinalEscape;
        if (matchWon)
        {
            State = RoomState.Won;
            EndedAtUtc = DateTime.UtcNow;
        }

        var solvedEvent = new PuzzleSolvedEvent
        {
            PuzzleId = puzzle.Id,
            PuzzleTitle = puzzle.Title,
            SolvedByUsername = username,
            SolvedByRole = role,
            NarrativeMessage = puzzle.SolvedNarrative,
            SolvedPuzzleCount = _solvedPuzzles.Count,
            TotalPuzzles = LabContentCatalog.Puzzles.Count
        };

        return new PuzzleSubmissionOutcome
        {
            Success = true,
            IsCorrect = true,
            PuzzleCompleted = true,
            MatchWon = matchWon,
            Message = puzzle.SolvedNarrative,
            SolvedEvent = solvedEvent,
            UnlockedEvents = unlockedEvents
        };
    }

    public HintRequestOutcome RequestHint(string? requestedPuzzleId)
    {
        if (State != RoomState.Playing)
        {
            return new HintRequestOutcome
            {
                Success = false,
                Message = "Không thể yêu cầu gợi ý khi trận đấu đã kết thúc."
            };
        }

        ServerPuzzleDefinition? targetPuzzle = null;
        if (!string.IsNullOrWhiteSpace(requestedPuzzleId))
        {
            if (!LabContentCatalog.PuzzlesById.TryGetValue(requestedPuzzleId, out ServerPuzzleDefinition? found))
            {
                return new HintRequestOutcome { Success = false, Message = "Mã câu đố không hợp lệ." };
            }

            if (_solvedPuzzles.Contains(found.Id))
            {
                return new HintRequestOutcome { Success = false, Message = "Câu đố này đã được giải rồi." };
            }

            if (!IsPuzzleUnlocked(found.Id))
            {
                return new HintRequestOutcome { Success = false, Message = "Câu đố này chưa được mở khóa." };
            }

            targetPuzzle = found;
        }
        else
        {
            // Automatically pick the earliest unlocked & unsolved puzzle.
            targetPuzzle = LabContentCatalog.Puzzles
                .OrderBy(p => p.OrderIndex)
                .FirstOrDefault(p => IsPuzzleUnlocked(p.Id) && !_solvedPuzzles.Contains(p.Id));
        }

        if (targetPuzzle is null)
        {
            return new HintRequestOutcome
            {
                Success = false,
                Message = "Không còn câu đố nào cần gợi ý."
            };
        }

        int currentLevel = _puzzleHintsRevealed[targetPuzzle.Id];
        if (currentLevel >= targetPuzzle.Hints.Length)
        {
            // Repeat the strongest hint without incrementing count further.
            return new HintRequestOutcome
            {
                Success = true,
                Message = "Đã hiển thị mức gợi ý cao nhất của câu đố này.",
                PuzzleId = targetPuzzle.Id,
                PuzzleTitle = targetPuzzle.Title,
                HintLevel = currentLevel,
                HintText = targetPuzzle.Hints[^1],
                TotalHintsUsed = HintCount
            };
        }

        int nextLevel = currentLevel + 1;
        _puzzleHintsRevealed[targetPuzzle.Id] = nextLevel;
        HintCount++;

        return new HintRequestOutcome
        {
            Success = true,
            Message = $"Gợi ý cấp {nextLevel}/{targetPuzzle.Hints.Length}",
            PuzzleId = targetPuzzle.Id,
            PuzzleTitle = targetPuzzle.Title,
            HintLevel = nextLevel,
            HintText = targetPuzzle.Hints[nextLevel - 1],
            TotalHintsUsed = HintCount
        };
    }

    public bool TryExpireByTimeout()
    {
        if (State != RoomState.Playing)
        {
            return false;
        }

        if (DateTime.UtcNow < DeadlineUtc)
        {
            return false;
        }

        State = RoomState.Lost;
        EndedAtUtc = DateTime.UtcNow;
        return true;
    }

    public bool TryAbort()
    {
        if (State != RoomState.Playing)
        {
            return false;
        }

        State = RoomState.Aborted;
        EndedAtUtc = DateTime.UtcNow;
        return true;
    }

    private List<ObjectUnlockedEvent> ApplyPuzzleRewardsAndUnlocks(string puzzleId)
    {
        var events = new List<ObjectUnlockedEvent>();

        void UnlockObject(string objectId, string message)
        {
            if (_unlockedObjects.Add(objectId) &&
                LabContentCatalog.ObjectsById.TryGetValue(objectId, out ServerObjectDefinition? obj))
            {
                events.Add(new ObjectUnlockedEvent
                {
                    ObjectId = obj.Id,
                    ObjectName = obj.Name,
                    TargetRole = obj.OwnerRole,
                    Message = message
                });
            }
        }

        switch (puzzleId)
        {
            case LabContentCatalog.Puzzle1SymbolDecoder:
                UnlockObject(LabContentCatalog.ObjSciChemistryBench,
                    "Bàn Tổng Hợp Hóa Chất tại Khu A đã mở khóa!");
                UnlockObject(LabContentCatalog.ObjOpFormulaManual,
                    "Tài Liệu Công Thức Ổn Định đã hiện lên trên bàn điều khiển Khu B!");
                break;

            case LabContentCatalog.Puzzle2PowerRestoration:
                UnlockObject(LabContentCatalog.ObjOpSecurityTerminal,
                    "Thiết Bị An Ninh Chính tại Khu B đã có điện và khởi động!");
                UnlockObject(LabContentCatalog.ObjSciLabMonitor,
                    "Màn Hình Bàn Thí Nghiệm tại Khu A đã sáng đèn!");
                break;

            case LabContentCatalog.Puzzle3ChemicalFormula:
                UnlockObject(LabContentCatalog.ObjSciSignalScope,
                    "Dao Động Ký tại Khu A đã hiện rõ sóng tín hiệu cứu hộ!");
                UnlockObject(LabContentCatalog.ObjOpRadioConsole,
                    "Máy Thu Phát Radio Khẩn Cấp tại Khu B đã sẵn sàng dò tần số!");
                break;

            case LabContentCatalog.Puzzle4SecurityPassword:
                UnlockObject(LabContentCatalog.ObjOpClassifiedDrawer,
                    "Ngăn Kéo Hồ Sơ Mật tại Khu B đã bật chốt khóa!");
                UnlockObject(LabContentCatalog.ObjOpIncidentArchive,
                    "Máy Lưu Trữ Hồ Sơ Sự Cố tại Khu B đã mở quyền truy cập!");
                UnlockObject(LabContentCatalog.ObjSciHiddenSafe,
                    "Két Bí Mật của Tiến sĩ Vance tại Khu A đã mở chốt từ trường!");
                break;

            case LabContentCatalog.Puzzle5FrequencySignal:
                if (!_inventories[PlayerRole.Operator].Contains(LabContentCatalog.ItemOverrideAlpha))
                {
                    _inventories[PlayerRole.Operator].Add(LabContentCatalog.ItemOverrideAlpha);
                }
                TryUnlockFinalEscapePanels(UnlockObject);
                break;

            case LabContentCatalog.Puzzle6SecretExperiment:
                if (!_inventories[PlayerRole.Scientist].Contains(LabContentCatalog.ItemOverrideBeta))
                {
                    _inventories[PlayerRole.Scientist].Add(LabContentCatalog.ItemOverrideBeta);
                }
                TryUnlockFinalEscapePanels(UnlockObject);
                break;
        }

        return events;
    }

    private void TryUnlockFinalEscapePanels(Action<string, string> unlockObject)
    {
        if (_solvedPuzzles.Contains(LabContentCatalog.Puzzle5FrequencySignal) &&
            _solvedPuzzles.Contains(LabContentCatalog.Puzzle6SecretExperiment))
        {
            unlockObject(LabContentCatalog.ObjSciExitPanel,
                "Bảng Khóa Cửa Khí Khu A đã mở khóa! Hãy trao đổi mã ghi đè với Operator!");
            unlockObject(LabContentCatalog.ObjOpExitPanel,
                "Bảng Điều Khiển Thoát Hiểm Khu B đã mở khóa! Hãy trao đổi mã ghi đè với Scientist!");
        }
    }

    private bool IsObjectPuzzleSolvedForRole(string puzzleId, PlayerRole role)
    {
        if (_solvedPuzzles.Contains(puzzleId))
        {
            return true;
        }

        if (puzzleId == LabContentCatalog.Puzzle7FinalEscape)
        {
            return (role == PlayerRole.Scientist && FinalScientistConfirmed) ||
                   (role == PlayerRole.Operator && FinalOperatorConfirmed);
        }

        return false;
    }

    private bool CanCollectItemFrom(ServerObjectDefinition obj, bool unlocked, bool alreadyCollected)
    {
        if (!unlocked || alreadyCollected || obj.CollectableItemId is null)
        {
            return false;
        }

        if (obj.CollectRequiresPuzzleSolved)
        {
            return obj.PuzzleId is not null && _solvedPuzzles.Contains(obj.PuzzleId);
        }

        return true;
    }

    private static InventoryItemDto ToInventoryDto(ServerItemDefinition def) => new()
    {
        Id = def.Id,
        Name = def.Name,
        IconKey = def.IconKey,
        Description = def.Description,
        InspectionText = def.InspectionText,
        TargetObjectId = def.TargetObjectId,
        ConsumedOnUse = def.ConsumedOnUse
    };
}
