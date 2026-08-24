using System.IO.Compression;
using System.Text;
using SAE.Pdf.Core;

namespace SAE.Pdf.Rendering;

public sealed class PdfGenerationOptions
{
    /// <summary>Título del documento (metadatos).</summary>
    public string? Title { get; set; }

    /// <summary>Autor del documento (metadatos).</summary>
    public string? Author { get; set; }
}

/// <summary>
/// Superficie de render que acumula operaciones por página y serializa un PDF válido
/// (fuentes estándar Type1 base 14, imágenes JPEG/PNG, streams FlateDecode).
/// Resuelve los tokens {{page}} y {{pages}} al momento de escribir cada página.
/// </summary>
public sealed class PdfRenderer : IRenderSurface
{
    private readonly List<PageOps> _pages = [];
    private readonly Dictionary<string, int> _fonts = new(StringComparer.Ordinal);
    private readonly Dictionary<ImageData, int> _imageRegistry = new();
    private readonly List<PdfImagePayload> _images = [];

    private PageOps? _current;

    public PdfGenerationOptions Options { get; set; } = new();

    // ---------- IRenderSurface ----------

    public void BeginPage(double width, double height)
    {
        _current = new PageOps(width, height);
        _pages.Add(_current);
    }

    public void EndPage() => _current = null;

    public void DrawText(string text, TextStyle style, double x, double baselineY,
        double rotationDegrees = 0, double opacity = 1)
    {
        RegisterStyle(style);
        Current().Add(new TextOp(ResolveTokens(text), style, x, baselineY, rotationDegrees, opacity));
    }

    public void DrawRectangle(Rect rect, Color? fill, Color? stroke = null, double strokeWidth = 1, double opacity = 1) =>
        Current().Add(new RectOp(rect, fill, stroke, strokeWidth, opacity));

    public void DrawLine(Point from, Point to, Color color, double strokeWidth, IReadOnlyList<double>? dash = null, double opacity = 1) =>
        Current().Add(new LineOp(from, to, color, strokeWidth, dash is { Count: > 0 } ? [.. dash] : null, opacity));

    public void DrawImage(ImageData image, Rect pdfRect, double opacity = 1)
    {
        if (!_imageRegistry.TryGetValue(image, out var index))
        {
            index = _images.Count;
            _images.Add(ImageEncoder.Encode(image));
            _imageRegistry[image] = index;
        }
        Current().Add(new ImageOp(index, pdfRect, opacity));
    }

    public void PushClip(Rect pdfRect) => Current().Add(new ClipOp(pdfRect));

    public void PopClip() => Current().Add(new PopClipOp());

    private PageOps Current() => _current ?? throw new InvalidOperationException("No hay página activa.");

    private static string ResolveTokens(string text) => text
        .Replace("{{page}}", "\u0001")
        .Replace("{{pages}}", "\u0002");

    // ---------- API de salida ----------

    public byte[] ToByteArray()
    {
        using var ms = new MemoryStream();
        WriteTo(ms);
        return ms.ToArray();
    }

    public void WriteTo(Stream output)
    {
        var total = Math.Max(1, _pages.Count);

        var writer = new PdfWriter(output);
        writer.WriteHeader("%PDF-1.7\n%\xE2\xE3\xCF\xD3\n");

        int catalogId = writer.Reserve();   // 1
        int pagesTreeId = writer.Reserve(); // 2

        var fontIds = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var key in _fonts.Keys.OrderBy(k => k, StringComparer.Ordinal))
            fontIds[key] = 0;

        foreach (var key in fontIds.Keys.ToList())
            fontIds[key] = writer.Reserve();

        var imageIds = Enumerable.Range(0, _images.Count).Select(_ => writer.Reserve()).ToArray();

        // Estados de opacidad (ExtGState) usados por marcas de agua u opacidad.
        var gsNames = new Dictionary<double, string>();
        var gsIds = new Dictionary<double, int>();
        {
            var distinct = _pages.SelectMany(p => p.Ops)
                .Select(OpacityOf).Where(o => o < 1.0)
                .Select(RoundOpacity).Distinct().OrderBy(o => o).ToList();

            if (distinct.Count > 0)
            {
                foreach (var o in distinct)
                    gsNames[o] = $"GS{GsIndex(o)}";
                gsNames[1.0] = $"GS{GsIndex(1.0)}"; // para restaurar
                foreach (var (o, _) in gsNames)
                    gsIds[o] = writer.Reserve();
            }
        }

        var pageIds = Enumerable.Range(0, _pages.Count).Select(_ => writer.Reserve()).ToArray();
        var contentIds = Enumerable.Range(0, _pages.Count).Select(_ => writer.Reserve()).ToArray();

        writer.BeginObject(catalogId)
              .Append("<< /Type /Catalog /Pages ").AppendRef(pagesTreeId).Append(" >>");

        string kids = string.Join(" ", pageIds.Select(id => FormattableString.Invariant($"{id} 0 R")));
        writer.BeginObject(pagesTreeId)
              .Append(FormattableString.Invariant($"<< /Type /Pages /Kids [{kids}] /Count {_pages.Count} >>"));

        foreach (var (key, id) in fontIds)
        {
            var spec = ParseResourceName(key);
            writer.BeginObject(id)
                  .Append("<< /Type /Font /Subtype /Type1 /BaseFont /")
                  .Append(PdfFontResolver.GetBaseFontName(spec.Family, spec.Style))
                  .Append(" /Encoding /WinAnsiEncoding >>");
        }

        for (int i = 0; i < _images.Count; i++)
        {
            var img = _images[i];
            writer.BeginObject(imageIds[i])
                  .Append(FormattableString.Invariant(
                       $"<< /Type /XObject /Subtype /Image /Width {img.Width} /Height {img.Height} /ColorSpace {img.ColorSpace} /BitsPerComponent 8 /Filter {img.Filter} /Length {img.Data.Length} >>\nstream\n"))
                  .WriteRaw(img.Data)
                  .Append("\nendstream");
        }

        foreach (var (opacity, id) in gsIds)
        {
            writer.BeginObject(id)
                  .Append(FormattableString.Invariant($"<< /Type /ExtGState /ca {opacity:0.###} /CA {opacity:0.###} >>"));
        }

        for (int p = 0; p < _pages.Count; p++)
        {
            writer.BeginObject(pageIds[p])
                  .Append(FormattableString.Invariant(
                       $"<< /Type /Page /Parent {pagesTreeId} 0 R /MediaBox [0 0 {_pages[p].Width:0.####} {_pages[p].Height:0.####}] "))
                  .Append(BuildResources(fontIds, imageIds, gsIds))
                  .Append(FormattableString.Invariant($" /Contents {contentIds[p]} 0 R >>"));
        }

        for (int p = 0; p < _pages.Count; p++)
        {
            byte[] stream = SerializeContent(_pages[p], p + 1, total, gsNames);
            writer.BeginObject(contentIds[p])
                  .Append(FormattableString.Invariant($"<< /Length {stream.Length} /Filter /FlateDecode >>\nstream\n"))
                  .WriteRaw(stream)
                  .Append("\nendstream");
        }

        if (!string.IsNullOrEmpty(Options.Title) || !string.IsNullOrEmpty(Options.Author))
        {
            int infoId = writer.Reserve();
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(Options.Title)) parts.Add($"/Title ({WinAnsiEncoding.EncodeAndEscape(Options.Title!)})");
            if (!string.IsNullOrEmpty(Options.Author)) parts.Add($"/Author ({WinAnsiEncoding.EncodeAndEscape(Options.Author!)})");
            writer.BeginObject(infoId).Append($"<< {string.Join(" ", parts)} >>");
        }

        writer.WriteXrefAndTrailer(catalogId);
    }

    private string BuildResources(Dictionary<string, int> fontIds, int[] imageIds, Dictionary<double, int> gsIds)
    {
        var sb = new StringBuilder("/Resources << ");
        if (fontIds.Count > 0)
        {
            sb.Append("/Font << ");
            foreach (var (key, id) in fontIds)
                sb.Append('/').Append(key).Append(' ').Append(id).Append(" 0 R ");
            sb.Append(">> ");
        }
        if (_images.Count > 0)
        {
            sb.Append("/XObject << ");
            for (int i = 0; i < imageIds.Length; i++)
                sb.Append("/Im").Append(i).Append(' ').Append(imageIds[i]).Append(" 0 R ");
            sb.Append(">> ");
        }
        if (gsIds.Count > 0)
        {
            sb.Append("/ExtGState << ");
            foreach (var (opacity, id) in gsIds.OrderBy(kv => kv.Key))
                sb.Append("/GS").Append(GsIndex(opacity)).Append(' ').Append(id).Append(" 0 R ");
            sb.Append(">> ");
        }
        sb.Append(">>");
        return sb.ToString();
    }

    private static int GsIndex(double opacity) =>
        opacity >= 1.0 ? 100 : (int)Math.Round(opacity * 1000);

    private byte[] SerializeContent(PageOps page, int pageNumber, int totalPages, IReadOnlyDictionary<double, string> gsNames)
    {
        var sb = new StringBuilder();
        var imagesOnPage = new HashSet<int>();
        double currentOpacity = 1.0;

        foreach (var op in page.Ops)
        {
            double opOpacity = RoundOpacity(OpacityOf(op));
            if (opOpacity != currentOpacity)
            {
                sb.Append('/').Append(gsNames[opOpacity]).Append(" gs\n");
                currentOpacity = opOpacity;
            }

            switch (op)
            {
                case TextOp t:
                    sb.Append("BT /").Append(PdfFontResolver.GetResourceName(t.Style.Family, t.Style.Style)).Append(' ')
                      .Append(N(t.Style.Size)).Append(" Tf ")
                      .Append(ColorOp(t.Style.Color, true)).Append(' ')
                      .Append(TextMatrix(t.RotationDegrees)).Append(' ')
                      .Append(N(t.X)).Append(' ').Append(N(t.Y))
                      .Append(" Tm (").Append(TokenizeForStream(t.Text, pageNumber, totalPages))
                      .Append(") Tj ET\n");
                    break;

                case RectOp r:
                    sb.Append("q ");
                    if (r.Fill.HasValue)
                        sb.Append(ColorOp(r.Fill.Value, true)).Append(' ');
                    if (r.Stroke.HasValue)
                        sb.Append(ColorOp(r.Stroke.Value, false))
                          .Append(' ').Append(N(r.StrokeWidth)).Append(" w ");
                    sb.Append(N(r.Rect.X)).Append(' ').Append(N(r.Rect.Y)).Append(' ')
                      .Append(N(Math.Max(0, r.Rect.Width))).Append(' ').Append(N(Math.Max(0, r.Rect.Height)))
                      .Append(" re ")
                      .Append((r.Fill.HasValue, r.Stroke.HasValue) switch
                      {
                          (true, true) => "B",
                          (true, false) => "f",
                          _ => "S"
                      })
                      .Append(" Q\n");
                    break;

                case LineOp l:
                    sb.Append("q ").Append(ColorOp(l.Color, false)).Append(' ')
                      .Append(N(l.StrokeWidth)).Append(" w [] 0 d ")
                      .Append(N(l.From.X)).Append(' ').Append(N(l.From.Y)).Append(" m ")
                      .Append(N(l.To.X)).Append(' ').Append(N(l.To.Y)).Append(" l S Q\n");
                    break;

                case ImageOp img:
                    imagesOnPage.Add(img.ImageIndex);
                    sb.Append("q ")
                      .Append(N(Math.Max(0.01, img.Rect.Width))).Append(" 0 0 ")
                      .Append(N(Math.Max(0.01, img.Rect.Height))).Append(' ')
                      .Append(N(img.Rect.X)).Append(' ').Append(N(img.Rect.Y))
                      .Append(" cm /Im").Append(img.ImageIndex).Append(" Do Q\n");
                    break;

                case ClipOp c:
                    sb.Append("q W n ")
                      .Append(N(c.Rect.X)).Append(' ').Append(N(c.Rect.Y)).Append(' ')
                      .Append(N(Math.Max(0, c.Rect.Width))).Append(' ').Append(N(Math.Max(0, c.Rect.Height)))
                      .Append(" re W n\n");
                    break;

                case PopClipOp:
                    sb.Append("Q\n");
                    break;
            }
        }

        if (imagesOnPage.Count == 0 && page.Ops.Count == 0)
            sb.Append("\n");

        var raw = Encoding.Latin1.GetBytes(sb.ToString());
        using var compressed = new MemoryStream();
        var zlib = new ZLibStream(compressed, CompressionLevel.Optimal);
        zlib.Write(raw);
        zlib.Dispose();
        return compressed.ToArray();
    }

    private static string TokenizeForStream(string text, int pageNumber, int totalPages) =>
        WinAnsiEncoding.EncodeAndEscape(text
            .Replace("\u0001", pageNumber.ToString())
            .Replace("\u0002", totalPages.ToString()));

    private static string TextMatrix(double rotationDegrees)
    {
        if (rotationDegrees == 0)
            return "1 0 0 1";

        double rad = rotationDegrees * Math.PI / 180;
        double a = Math.Cos(rad), b = Math.Sin(rad), c = -Math.Sin(rad), d = Math.Cos(rad);
        return FormattableString.Invariant($"{a:0.####} {b:0.####} {c:0.####} {d:0.####}");
    }

    private static double OpacityOf(ContentOp op) => op switch
    {
        TextOp t => t.Opacity,
        RectOp r => r.Opacity,
        LineOp l => l.Opacity,
        ImageOp i => i.Opacity,
        _ => 1.0
    };

    private static double RoundOpacity(double o) => Math.Round(o, 3);

    private static string N(double v) =>
        v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private static string ColorOp(Color c, bool fill)
    {
        char op = fill ? 'r' : 'R';
        return FormattableString.Invariant(
            $"{c.RedComponent:0.####} {c.GreenComponent:0.####} {c.BlueComponent:0.####} {op}g");
    }

    private void RegisterStyle(TextStyle style)
    {
        var key = PdfFontResolver.GetResourceName(style.Family, style.Style);
        _fonts.TryAdd(key, 0);
    }

    private static (FontFamily Family, FontStyle Style) ParseResourceName(string key)
    {
        foreach (FontFamily family in Enum.GetValues<FontFamily>())
        {
            if (key.StartsWith(family.ToString()))
            {
                var stylePart = key[family.ToString().Length..].Trim('_');
                FontStyle style = FontStyle.Normal;
                if (stylePart.Contains("Bold")) style |= FontStyle.Bold;
                if (stylePart.Contains("Italic")) style |= FontStyle.Italic;
                return (family, style);
            }
        }
        return (FontFamily.Helvetica, FontStyle.Normal);
    }
}

// ---------- ops ----------

internal abstract record ContentOp;

internal sealed record TextOp(string Text, TextStyle Style, double X, double Y, double RotationDegrees, double Opacity) : ContentOp;
internal sealed record RectOp(Rect Rect, Color? Fill, Color? Stroke, double StrokeWidth, double Opacity) : ContentOp;
internal sealed record LineOp(Point From, Point To, Color Color, double StrokeWidth, double[]? DashPattern, double Opacity) : ContentOp;
internal sealed record ImageOp(int ImageIndex, Rect Rect, double Opacity) : ContentOp;
internal sealed record ClipOp(Rect Rect) : ContentOp;
internal sealed record PopClipOp : ContentOp;

internal sealed class PageOps(double width, double height)
{
    public double Width { get; } = width;
    public double Height { get; } = height;
    public List<ContentOp> Ops { get; } = [];

    public void Add(ContentOp op) => Ops.Add(op);
}

