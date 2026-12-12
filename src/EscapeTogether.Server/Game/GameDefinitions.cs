using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Server.Game;

/// <summary>
/// Server-only immutable definition of an interactive object inside Sector A or Sector B.
/// Never expose private clue text to the opposing player role.
/// </summary>
public sealed class ServerObjectDefinition
{
    public required string Id { get; init; }
    public required PlayerRole OwnerRole { get; init; }
    public required string Name { get; init; }
    public required string ShortLabel { get; init; }
    public required double X { get; init; }
    public required double Y { get; init; }
    public required double Width { get; init; }
    public required double Height { get; init; }
    public required string LockedDescription { get; init; }
    public required string AvailableDescription { get; init; }
    public string? ClueText { get; init; }
    public string? ClueTextAfterItemUsed { get; init; }
    public string? SolvedDescription { get; init; }
    public bool StartsUnlocked { get; init; } = true;
    public string? PuzzleId { get; init; }
    public PuzzleInteractionKind InteractionKind { get; init; } = PuzzleInteractionKind.None;
    public string? InputPrompt { get; init; }
    public string? InputFormatHint { get; init; }
    public string? CollectableItemId { get; init; }
    public bool CollectRequiresPuzzleSolved { get; init; }
    public string? RequiredItemId { get; init; }
}

/// <summary>
/// Server-only immutable definition of an inventory item.
/// </summary>
public sealed class ServerItemDefinition
{
    public required string Id { get; init; }
    public required PlayerRole OwnerRole { get; init; }
    public required string Name { get; init; }
    public required string IconKey { get; init; }
    public required string Description { get; init; }
    public required string InspectionText { get; init; }
    public string? TargetObjectId { get; init; }
    public bool ConsumedOnUse { get; init; } = true;
}

/// <summary>
/// Server-only immutable definition of one of the 7 cooperative puzzles,
/// including secret answers, prerequisites, and 3 progressive hints.
/// </summary>
public sealed class ServerPuzzleDefinition
{
    public required string Id { get; init; }
    public required int OrderIndex { get; init; }
    public required string Title { get; init; }
    public required PlayerRole SolverRole { get; init; } // PlayerRole.None means BOTH roles must submit (Puzzle 7).
    public required string[] Prerequisites { get; init; }
    public string? RequiredInstalledObjectId { get; init; }
    public required string[] Hints { get; init; }
    public required string SolvedNarrative { get; init; }
}
