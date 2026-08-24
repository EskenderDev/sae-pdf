using System.Text;
using SAE.Pdf.Core;

namespace SAE.Pdf.Rendering;

/// <summary>Escritor secuencial de objetos PDF con tabla xref.</summary>
internal sealed class PdfWriter(Stream output)
{
    private readonly Stream _output = output;
    private readonly List<long> _offsets = [];
    private int _nextId;

    public int Reserve() => ++_nextId;

    public void WriteHeader(string header)
    {
        var bytes = Encoding.Latin1.GetBytes(header);
        _output.Write(bytes);
    }

    private PdfWriter Begin()
    {
        _offsets.Add(_output.Position);
        return this;
    }

    public PdfWriter BeginObject(int id)
    {
        Begin();
        var head = Encoding.Latin1.GetBytes($"{id} 0 obj\n");
        _output.Write(head);
        return this;
    }

    public PdfWriter Append(string text)
    {
        var bytes = Encoding.Latin1.GetBytes(text);
        _output.Write(bytes);
        return this;
    }

    public PdfWriter AppendRef(int objectId) => Append(FormattableString.Invariant($"{objectId} 0 R"));

    public PdfWriter WriteRaw(byte[] data)
    {
        _output.Write(data);
        return this;
    }

    public void WriteXrefAndTrailer(int rootObjectId)
    {
        long xrefOffset = _output.Position;

        var sb = new StringBuilder();
        sb.Append("xref\n");
        sb.Append($"0 {_nextId + 1}\n");
        sb.Append("0000000000 65535 f \n");

        foreach (var offset in _offsets)
            sb.Append($"{offset:D10} 00000 n \n");

        sb.Append("trailer\n");
        sb.Append($"<< /Size {_nextId + 1} /Root {rootObjectId} 0 R >>\n");
        sb.Append($"startxref\n{xrefOffset}\n%%EOF\n");

        var bytes = Encoding.ASCII.GetBytes(sb.ToString());
        _output.Write(bytes);
        _output.Flush();
    }
}

/// <summary>Mapea (familia, estilo) a los nombres base-14 y a nombres de recurso /F*.</summary>
public static class PdfFontResolver
{
    public static string GetBaseFontName(FontFamily family, FontStyle style)
    {
        bool bold = (style & FontStyle.Bold) != 0;
        bool italic = (style & FontStyle.Italic) != 0;

        return family switch
        {
            FontFamily.Courier => Pick("Courier", "Courier-Bold", "Courier-Oblique", "Courier-BoldOblique", bold, italic),
            FontFamily.Times => Pick("Times-Roman", "Times-Bold", "Times-Italic", "Times-BoldItalic", bold, italic),
            _ => Pick("Helvetica", "Helvetica-Bold", "Helvetica-Oblique", "Helvetica-BoldOblique", bold, italic)
        };
    }

    /// <summary>Nombre de recurso estable para el diccionario /Resources.</summary>
    public static string GetResourceName(FontFamily family, FontStyle style) =>
        $"{family}_{style}";

    private static string Pick(string normal, string bold, string italic, string boldItalic, bool b, bool i) =>
        b && i ? boldItalic : b ? bold : i ? italic : normal;
}
