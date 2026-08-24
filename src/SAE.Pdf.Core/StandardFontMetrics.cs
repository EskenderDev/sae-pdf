namespace SAE.Pdf.Core;

/// <summary>
/// Métricas de las fuentes estándar (base 14) del PDF. Los anchos están en unidades /1000.
/// Los caracteres acentados se aproximan al ancho de su letra base.
/// </summary>
public static class StandardFontMetrics
{
    private const double AscenderRatio = 0.76;

    public static double Ascent(double fontSize) => fontSize * AscenderRatio;

    public static double GetAdvance(char c, FontFamily family, FontStyle style, double size)
    {
        var width1000 = GetWidthUnits(c, family, style);
        return width1000 * size / 1000.0;
    }

    public static double GetTextWidth(string text, FontFamily family, FontStyle style, double size)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        double total = 0;
        foreach (var ch in text)
            total += GetWidthUnits(ch, family, style);
        return total * size / 1000.0;
    }

    internal static double GetSpaceWidth(FontFamily family, FontStyle style, double size) =>
        GetAdvance(' ', family, style, size);

    private static double GetWidthUnits(char c, FontFamily family, FontStyle style)
    {
        int index = c;
        if (index > 126)
            return GetExtendedWidth(c, family, style);

        // Las tablas cubren los caracteres 32..126 (95 entradas).
        int slot = index - 32;
        if (slot < 0)
            return char.IsWhiteSpace(c) ? GetWidthUnits(' ', family, style) : 0;

        bool bold = (style & FontStyle.Bold) != 0;
        bool italic = (style & FontStyle.Italic) != 0;

        return (family, bold, italic) switch
        {
            (FontFamily.Courier, _, _) => 600,
            (FontFamily.Times, false, false) => TimesRegular[slot],
            (FontFamily.Times, true, false) => TimesBold[slot],
            (FontFamily.Times, false, true) => TimesItalic[slot],
            (FontFamily.Times, true, true) => TimesBoldItalic[slot],
            (_, false, false) => HelveticaRegular[slot],
            (_, true, false) => HelveticaBold[slot],
            (_, false, true) => HelveticaOblique[slot],
            (_, true, true) => HelveticaBoldOblique[slot]
        };
    }

    private static double GetExtendedWidth(char c, FontFamily family, FontStyle style)
    {
        char baseLetter = char.ToLowerInvariant(c) switch
        {
            'á' or 'à' or 'ä' or 'â' or 'ã' or 'å' => 'a',
            'é' or 'è' or 'ë' or 'ê' => 'e',
            'í' or 'ì' or 'ï' or 'î' => 'i',
            'ó' or 'ò' or 'ö' or 'ô' or 'õ' => 'o',
            'ú' or 'ù' or 'ü' or 'û' => 'u',
            'ñ' => 'n',
            'ç' => 'c',
            _ => '\0'
        };

        if (baseLetter != '\0')
            return GetWidthUnits(baseLetter, family, style);

        if (char.ToUpperInvariant(c) is 'Á' or 'À' or 'Ä' or 'Â' or 'Ã' or 'Å') return GetWidthUnits('A', family, style);
        if (char.ToUpperInvariant(c) is 'É' or 'È' or 'Ë' or 'Ê') return GetWidthUnits('E', family, style);
        if (char.ToUpperInvariant(c) is 'Í' or 'Ì' or 'Ï' or 'Î') return GetWidthUnits('I', family, style);
        if (char.ToUpperInvariant(c) is 'Ó' or 'Ò' or 'Ö' or 'Ô' or 'Õ') return GetWidthUnits('O', family, style);
        if (char.ToUpperInvariant(c) is 'Ú' or 'Ù' or 'Ü' or 'Û') return GetWidthUnits('U', family, style);
        if (char.ToUpperInvariant(c) is 'Ñ') return GetWidthUnits('N', family, style);

        return family == FontFamily.Courier ? 600 : 556 * (c > 8000 ? 1.0 : 1.0);
    }

    private static readonly double[] HelveticaRegular = Build(
        "278 278 355 556 556 889 667 191 333 333 389 584 278 333 278 278 " +
        "556 556 556 556 556 556 556 556 556 556 278 278 584 584 584 556 " +
        "1015 667 667 722 722 667 611 778 722 278 500 667 556 833 722 778 " +
        "667 778 722 667 611 722 667 944 667 667 611 278 278 278 469 556 " +
        "333 556 556 500 556 556 278 556 556 222 222 500 222 833 556 556 " +
        "556 556 333 500 278 556 500 722 500 500 500 334 260 334 584");

    private static readonly double[] HelveticaBold = Build(
        "278 333 474 556 556 889 722 238 333 333 389 584 278 333 278 278 " +
        "556 556 556 556 556 556 556 556 556 556 333 333 584 584 584 611 " +
        "975 722 722 722 722 667 611 778 722 278 556 722 611 833 722 778 " +
        "667 778 722 667 611 722 667 944 667 667 611 333 278 333 584 556 " +
        "333 556 611 556 611 556 333 611 611 278 278 556 278 889 611 611 " +
        "611 611 389 556 333 611 556 778 556 556 500 389 280 389 584");

    private static readonly double[] HelveticaOblique = HelveticaRegular;
    private static readonly double[] HelveticaBoldOblique = HelveticaBold;

    private static readonly double[] TimesRegular = Build(
        "250 333 408 500 500 833 778 180 333 333 500 564 250 333 250 278 " +
        "500 500 500 500 500 500 500 500 500 500 278 278 444 564 444 444 " +
        "721 722 667 667 722 611 556 722 722 333 389 722 611 889 722 722 " +
        "556 722 667 556 611 722 667 944 667 667 611 333 278 333 469 500 " +
        "333 444 500 444 500 444 333 500 500 278 278 444 278 722 500 500 " +
        "500 500 333 389 278 500 444 667 444 444 389 400 275 400 541");

    private static readonly double[] TimesBold = Build(
        "250 333 555 500 500 1000 833 278 333 333 500 570 250 333 250 278 " +
        "500 500 500 500 500 500 500 500 500 500 333 333 494 570 494 500 " +
        "832 722 667 722 722 667 611 778 778 389 500 778 667 944 722 778 " +
        "611 778 722 556 667 722 722 1000 722 722 667 333 278 333 581 556 " +
        "333 556 611 556 611 556 389 611 611 333 333 556 333 889 611 611 " +
        "611 611 389 556 333 611 556 778 556 556 500 389 280 389 584");

    private static readonly double[] TimesItalic = Build(
        "250 333 420 500 500 833 778 214 333 333 500 675 250 333 250 278 " +
        "500 500 500 500 500 500 500 500 500 500 333 333 494 683 494 444 " +
        "762 667 556 667 722 611 556 722 667 333 389 722 611 889 667 722 " +
        "556 667 611 500 556 722 611 833 611 556 556 389 278 389 422 500 " +
        "333 500 500 444 500 444 278 500 500 278 278 444 278 722 500 500 " +
        "500 500 389 389 278 500 444 667 444 389 375 365 275 365 541");

    private static readonly double[] TimesBoldItalic = TimesBold;

    private static double[] Build(string compact)
    {
        var tokens = compact.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var widths = new double[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
            widths[i] = double.Parse(tokens[i], System.Globalization.CultureInfo.InvariantCulture);
        return widths;
    }
}
