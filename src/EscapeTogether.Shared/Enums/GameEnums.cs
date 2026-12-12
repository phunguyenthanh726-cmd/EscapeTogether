namespace EscapeTogether.Shared.Enums;

public enum PlayerRole
{
    None = 0,
    Scientist = 1,
    Operator = 2
}

public enum RoomState
{
    Waiting = 0,
    Ready = 1,
    Playing = 2,
    Won = 3,
    Lost = 4,
    Aborted = 5
}

public enum MatchResult
{
    Won = 0,
    Lost = 1,
    Aborted = 2
}

public enum ObjectVisualState
{
    Locked = 0,
    Available = 1,
    Interactive = 2,
    Solved = 3,
    Collected = 4
}

public enum PuzzleInteractionKind
{
    None = 0,
    Keypad = 1,
    BreakerSwitches = 2,
    ChemicalMixer = 3,
    TextPassword = 4,
    RadioFrequency = 5,
    DocumentDecrypt = 6,
    DualOverride = 7
}
