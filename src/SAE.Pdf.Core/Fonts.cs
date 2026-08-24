namespace SAE.Pdf.Core;

[Flags]
public enum FontStyle
{
    Normal = 0,
    Bold = 1,
    Italic = 2
}

public enum FontFamily
{
    Helvetica,
    Times,
    Courier
}

public sealed record TextStyle
{
    public FontFamily Family { get; init; } = FontFamily.Helvetica;
    public FontStyle Style { get; init; } = FontStyle.Normal;
    public double Size { get; init; } = 11;
    public Color Color { get; init; } = Color.Black;
    public double LineHeightMultiplier { get; init; } = 1.32;

    public static TextStyle Default { get; } = new();

    public TextStyle Bold() => this with { Style = Style | FontStyle.Bold };
    public TextStyle NotBold() => this with { Style = Style & ~FontStyle.Bold };
    public TextStyle Italic() => this with { Style = Style | FontStyle.Italic };
    public TextStyle WithSize(double size) => this with { Size = size };
    public TextStyle Typeface(FontFamily family) => this with { Family = family };
    public TextStyle Colored(Color color) => this with { Color = color };
}
