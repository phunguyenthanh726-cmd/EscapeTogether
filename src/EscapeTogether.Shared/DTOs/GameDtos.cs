using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Shared.DTOs;

public sealed class RoomObjectDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShortLabel { get; set; } = string.Empty;
    public ObjectVisualState VisualState { get; set; }

    // Normalized hotspot coordinates (0.0 .. 1.0) relative to the 16:9 room artwork.
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }

    public string? PuzzleId { get; set; }
    public PuzzleInteractionKind InteractionKind { get; set; }
    public bool CanCollectItem { get; set; }
    public string? CollectableItemName { get; set; }
    public string? RequiresItemId { get; set; }
    public bool ItemInstalled { get; set; }
}

public sealed class InventoryItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string IconKey { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string InspectionText { get; set; } = string.Empty;
    public string? TargetObjectId { get; set; }
    public bool ConsumedOnUse { get; set; }
}

public sealed class PuzzleStatusDto
{
    public string PuzzleId { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsUnlocked { get; set; }
    public bool IsSolved { get; set; }
    public int HintsRevealed { get; set; }
    public int MaxHints { get; set; } = 3;
}

public sealed class GameStateSnapshotDto
{
    public string RoomCode { get; set; } = string.Empty;
    public RoomState State { get; set; }
    public PlayerRole YourRole { get; set; }
    public string RoomTitle { get; set; } = string.Empty;
    public string PartnerUsername { get; set; } = string.Empty;
    public bool PartnerConnected { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public int RemainingSeconds { get; set; }
    public int TotalPuzzles { get; set; } = 7;
    public int SolvedPuzzleCount { get; set; }
    public int HintCount { get; set; }
    public bool FinalScientistConfirmed { get; set; }
    public bool FinalOperatorConfirmed { get; set; }
    public List<RoomObjectDto> Objects { get; set; } = [];
    public List<InventoryItemDto> Inventory { get; set; } = [];
    public List<PuzzleStatusDto> Puzzles { get; set; } = [];
}

public sealed class GetGameStateRequest
{
}

public sealed class GetGameStateResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public GameStateSnapshotDto? GameState { get; set; }
}

public sealed class InteractObjectRequest
{
    public string ObjectId { get; set; } = string.Empty;
}

public sealed class InteractObjectResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string ObjectId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ClueText { get; set; }
    public bool IsLocked { get; set; }
    public bool CanCollectItem { get; set; }
    public string? CollectableItemId { get; set; }
    public string? CollectableItemName { get; set; }
    public bool CanSubmitPuzzle { get; set; }
    public string? PuzzleId { get; set; }
    public PuzzleInteractionKind InteractionKind { get; set; }
    public string? InputPrompt { get; set; }
    public string? InputFormatHint { get; set; }
    public string? RequiredItemId { get; set; }
    public string? RequiredItemName { get; set; }
    public bool ItemInstalled { get; set; }
    public bool PuzzleSolved { get; set; }
}

public sealed class CollectItemRequest
{
    public string ObjectId { get; set; } = string.Empty;
}

public sealed class CollectItemResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public InventoryItemDto? CollectedItem { get; set; }
}

public sealed class InspectItemRequest
{
    public string ItemId { get; set; } = string.Empty;
}

public sealed class InspectItemResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public InventoryItemDto? Item { get; set; }
}

public sealed class UseItemRequest
{
    public string ItemId { get; set; } = string.Empty;
    public string TargetObjectId { get; set; } = string.Empty;
}

public sealed class UseItemResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool ItemConsumed { get; set; }
    public string? RevealedClue { get; set; }
}

public sealed class SubmitPuzzleRequest
{
    public string PuzzleId { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
}

public sealed class SubmitPuzzleResponse
{
    public bool Success { get; set; }
    public bool IsCorrect { get; set; }
    public bool PuzzleCompleted { get; set; }
    public string PuzzleId { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public sealed class PuzzleSolvedEvent
{
    public string PuzzleId { get; set; } = string.Empty;
    public string PuzzleTitle { get; set; } = string.Empty;
    public string SolvedByUsername { get; set; } = string.Empty;
    public PlayerRole SolvedByRole { get; set; }
    public string NarrativeMessage { get; set; } = string.Empty;
    public int SolvedPuzzleCount { get; set; }
    public int TotalPuzzles { get; set; } = 7;
}

public sealed class ObjectUnlockedEvent
{
    public string ObjectId { get; set; } = string.Empty;
    public string ObjectName { get; set; } = string.Empty;
    public PlayerRole TargetRole { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class RequestHintRequest
{
    public string? PuzzleId { get; set; }
}

public sealed class RequestHintResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? PuzzleId { get; set; }
    public string? PuzzleTitle { get; set; }
    public int HintLevel { get; set; }
    public string? HintText { get; set; }
    public int TotalHintsUsed { get; set; }
}

public sealed class HintReceivedEvent
{
    public string RequestedByUsername { get; set; } = string.Empty;
    public string PuzzleId { get; set; } = string.Empty;
    public string PuzzleTitle { get; set; } = string.Empty;
    public int HintLevel { get; set; }
    public string HintText { get; set; } = string.Empty;
    public int TotalHintsUsed { get; set; }
}

public sealed class TimerSyncEvent
{
    public DateTime ServerUtcNow { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public int RemainingSeconds { get; set; }
}

public sealed class GameEndedEvent
{
    public string RoomCode { get; set; } = string.Empty;
    public MatchResult Result { get; set; }
    public string Reason { get; set; } = string.Empty;
    public int DurationSeconds { get; set; }
    public int SolvedPuzzleCount { get; set; }
    public int TotalPuzzles { get; set; } = 7;
    public int HintCount { get; set; }
    public string ScientistUsername { get; set; } = string.Empty;
    public string OperatorUsername { get; set; } = string.Empty;
}

public sealed class SystemNotificationEvent
{
    public string Severity { get; set; } = "Info"; // Info, Success, Warning, Danger
    public string Message { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
}
