namespace SAE.Pdf.Core;

public readonly record struct Color(byte R, byte G, byte B, byte A = 255)
{
    public static readonly Color Black = new(0, 0, 0);
    public static readonly Color White = new(255, 255, 255);
    public static readonly Color Gray = new(128, 128, 128);
    public static readonly Color LightGray = new(211, 211, 211);
    public static readonly Color DarkGray = new(64, 64, 64);
    public static readonly Color Red = new(220, 53, 69);
    public static readonly Color Blue = new(13, 110, 253);

    public static Color FromHex(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            throw new ArgumentException("Color vacío.", nameof(hex));

        hex = hex.TrimStart('#');

        if (hex.Length == 3)
            hex = $"{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}";
        if (hex.Length == 8)
            hex = hex[..6];

        if (hex.Length != 6 || !Uri.IsHexDigit(hex[0]))
            throw new FormatException($"Color hexadecimal inválido: '{hex}'.");

        return new Color(
            Convert.ToByte(hex[..2], 16),
            Convert.ToByte(hex.Substring(2, 2), 16),
            Convert.ToByte(hex.Substring(4, 2), 16));
    }

    public static Color Parse(string value) => FromHex(value);

    public double RedComponent => R / 255.0;
    public double GreenComponent => G / 255.0;
    public double BlueComponent => B / 255.0;

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}
