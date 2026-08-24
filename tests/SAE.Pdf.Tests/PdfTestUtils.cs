using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using SAE.Pdf;
using SAE.Pdf.Core;

namespace SAE.Pdf.Tests;

/// <summary>Utilidades para inspeccionar PDFs generados sin dependencias externas.</summary>
internal static class PdfTestUtils
{
    /// <summary>Genera un documento simple con los bloques indicados.</summary>
    public static byte[] Simple(Action<PageDescriptor> body, Action<DocumentDescriptor>? setup = null)
    {
        return PdfDocument.Create(doc =>
        {
            setup?.Invoke(doc);
            doc.Page(body);
        }).GenerateBytes();
    }

    /// <summary>Infla todos los streams FlateDecode del PDF y concatena el resultado.</summary>
    public static string InflatedContent(byte[] pdf)
    {
        var raw = Encoding.Latin1.GetString(pdf);
        var sb = new StringBuilder();

        foreach (Match m in Regex.Matches(raw, @"stream\r?\n"))
        {
            int start = m.Index + m.Length;
            int end = raw.IndexOf("endstream", start, StringComparison.Ordinal);
            if (end < 0) continue;

            var bytes = new byte[end - start];
            Buffer.BlockCopy(pdf, start, bytes, 0, bytes.Length);

            try
            {
                using var input = new MemoryStream(bytes);
                using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                using var reader = new StreamReader(zlib, Encoding.Latin1);
                sb.Append(reader.ReadToEnd());
            }
            catch { /* stream no-Flate (imágenes DCT, etc.) */ }
        }

        return sb.ToString();
    }

    public static void AssertValidPdf(byte[] pdf)
    {
        Assert.NotEmpty(pdf);
        Assert.StartsWith("%PDF-1.7", Encoding.ASCII.GetString(pdf, 0, 8));

        var raw = Encoding.Latin1.GetString(pdf);
        Assert.Contains("%%EOF", raw);
        Assert.Contains("/Type /Catalog", raw);
        Assert.Contains("/Type /Page", raw);

        // startxref debe apuntar exactamente al inicio de la tabla xref
        int sx = raw.LastIndexOf("startxref");
        Assert.True(sx >= 0, "falta startxref");
        int offset = int.Parse(raw[(sx + 9)..].Trim().Split(['\r', '\n'])[0]);
        Assert.Equal("xref", raw[offset..(offset + 4)]);

        // xref debe cubrir la cantidad correcta de objetos
        var xrefSection = raw[offset..];
        var countMatch = Regex.Match(xrefSection, @"xref\s+(\d+)\s+(\d+)");
        Assert.True(countMatch.Success);
        int expected = int.Parse(countMatch.Groups[2].Value);
        int entries = Regex.Matches(xrefSection, @"\n\d{10} \d{5} [nf]").Count;
        Assert.Equal(expected, entries);

        // cada offset del xref debe apuntar a su propio objeto "N 0 obj" (orden secuencial)
        var offsets = Regex.Matches(xrefSection, @"\n(\d{10}) \d{5} n");
        for (int i = 0; i < offsets.Count; i++)
        {
            long objOffset = long.Parse(offsets[i].Groups[1].Value);
            string expectedHeader = $"{i + 1} 0 obj";
            Assert.Equal(expectedHeader, raw[(int)objOffset..(int)(objOffset + expectedHeader.Length)]);
        }
    }

    public static int CountPages(byte[] pdf) =>
        Regex.Matches(Encoding.Latin1.GetString(pdf), "/Type /Page[^s]").Count;
}
