using SAE.Pdf;
using SAE.Pdf.Core;

namespace SAE.Pdf.Tests;

public class PdfStructuralTests
{
    [Fact]
    public void Documento_Simple_ProducePdfValido()
    {
        var pdf = PdfTestUtils.Simple(page => page
            .Content(col => col.Text("Hola SAE.Pdf")));

        PdfTestUtils.AssertValidPdf(pdf);
        Assert.Equal(1, PdfTestUtils.CountPages(pdf));

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("BT", content);
        Assert.Contains("(Hola)", content);
    }

    [Fact]
    public void Contenido_Largo_GeneraMultiplesPaginas()
    {
        var pdf = PdfTestUtils.Simple(page => page
            .Content(col => col.Column(list =>
            {
                for (int i = 0; i < 120; i++)
                    list.Item().Text($"Línea {i} de contenido para forzar paginación automática");
            })));

        PdfTestUtils.AssertValidPdf(pdf);
        Assert.True(PdfTestUtils.CountPages(pdf) >= 2, "debería paginar a 2+ páginas");
    }

    [Fact]
    public void Footer_MuestraNumerosDePagina()
    {
        var pdf = PdfTestUtils.Simple(
            page => page
                .Footer(f => f.Text(t => t.Span("Página {{page}} de {{pages}}")))
                .Content(col => col.Column(list =>
                {
                    for (int i = 0; i < 150; i++)
                        list.Item().Text($"Renglón {i}");
                })));

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(Página)", content);
        Assert.Contains("(1)", content);
        Assert.Contains("(2)", content);
    }

    [Fact]
    public void PageBreak_FuerzaNuevaPagina()
    {
        var pdf = PdfTestUtils.Simple(page => page
            .Content(col => col.Column(list =>
            {
                list.Item().Text("Primera página");
                list.Item().PageBreak();
                list.Item().Text("Segunda página");
            })));

        Assert.Equal(2, PdfTestUtils.CountPages(pdf));
        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(Primera)", content);
        Assert.Contains("(página)", content);
        Assert.Contains("(Segunda)", content);
    }

    [Fact]
    public async Task GenerarAArchivo_EscribeBytes()
    {
        string path = Path.Combine(Path.GetTempPath(), $"sae-pdf-{Guid.NewGuid():N}.pdf");
        try
        {
            PdfDocument.Create(doc => doc.Page(p => p.Content(c => c.Text("archivo"))))
                .Titled("prueba")
                .Generate(path);

            var bytes = await File.ReadAllBytesAsync(path);
            PdfTestUtils.AssertValidPdf(bytes);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

public class TextLayoutTests
{
    private static List<TextRunSpec> Run(string text, double size = 11) =>
    [
        new(text, TextStyle.Default.WithSize(size))
    ];

    [Fact]
    public void Texto_Corto_NoSeDivide()
    {
        var lines = TextLayouter.Wrap(Run("Hola mundo"), 500);
        Assert.Single(lines);
    }

    [Fact]
    public void Texto_Largo_SeDivideEnVariasLineas()
    {
        var lines = TextLayouter.Wrap(
            Run("Esta es una frase suficientemente larga como para necesitar varias líneas de texto"), 150);
        Assert.True(lines.Count > 1);
        foreach (var line in lines)
            Assert.True(line.Width <= 150 + 0.01);
    }

    [Fact]
    public void Palabra_Mas_Ancha_Que_La_Lineas_SeRompePorCaracteres()
    {
        var lines = TextLayouter.Wrap(Run("Supercalifragilisticospialidoso"), 60);
        Assert.True(lines.Count > 1);
    }
}

