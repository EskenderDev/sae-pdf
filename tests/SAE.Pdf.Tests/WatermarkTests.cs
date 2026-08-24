using System.Text;
using SAE.Pdf;
using SAE.Pdf.Core;

namespace SAE.Pdf.Tests;

public class WatermarkTests
{
    [Fact]
    public void WatermarkTexto_EmiteExtGState_Y_Rotacion()
    {
        var pdf = PdfDocument.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.WatermarkText("BORRADOR", 48, "#B23A3A", 0.15, 45);
            page.Content(c => c.Text("contenido normal"));
        })).GenerateBytes();

        PdfTestUtils.AssertValidPdf(pdf);
        string raw = Encoding.Latin1.GetString(pdf);

        Assert.Contains("/ExtGState", raw);
        Assert.Contains("/ca 0.15", raw);

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(BORRADOR)", content);
        Assert.Contains("gs", content);
        // rotación de 45°: cos/sen ≈ 0.7071 (matriz de texto no identidad)
        Assert.Contains("0.7071", content);
    }

    [Fact]
    public void WatermarkTexto_SinRotacion_UsaMatrizIdentidad()
    {
        var pdf = PdfDocument.Create(doc => doc.Page(page =>
        {
            page.WatermarkText("COPIA", 40, "#000000", 0.2, 0);
            page.Content(c => c.Text("x"));
        })).GenerateBytes();

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(COPIA)", content);
        Assert.Contains("1 0 0 1", content);
    }

    [Fact]
    public void WatermarkImagen_CentraElLogotipo()
    {
        var logo = QrCode.ToImage("logo", moduleScale: 3);
        var pdf = PdfDocument.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.WatermarkImage(logo, 0.25);
            page.Content(c => c.Text("contenido"));
        })).GenerateBytes();

        PdfTestUtils.AssertValidPdf(pdf);
        string raw = Encoding.Latin1.GetString(pdf);
        Assert.Contains("/ExtGState", raw);
        Assert.Contains("/ca 0.25", raw);
        Assert.Contains("/Subtype /Image", raw);
    }

    [Fact]
    public void Watermark_JSON_SeCompila()
    {
        var pdf = PdfDocument.FromTemplate("""
        {
          "pageSize": "A4",
          "watermark": { "type": "text", "text": "ANULADO", "fontSize": 60, "opacity": 0.2, "rotation": 45, "color": "#B23A3A" },
          "content": { "type": "text", "text": "Hola" }
        }
        """).GenerateBytes();

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(ANULADO)", content);
        Assert.Contains("(Hola)", content);
    }
}
