namespace MagicKeyboard;

internal enum ModeKind
{
    Normal,
    Mouse,
    Nav,
    Lower,
    Hint,
    Practice,
    SpecialTyping,
    Toast
}

internal readonly record struct ModeStatus(ModeKind Kind, string Label)
{
    public static readonly ModeStatus Normal = new(ModeKind.Normal, "NORMAL");
}
