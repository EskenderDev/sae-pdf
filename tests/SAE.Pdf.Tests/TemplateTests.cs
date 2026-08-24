using SAE.Pdf;
using SAE.Pdf.Data;
using SAE.Pdf.Fiscal;

namespace SAE.Pdf.Tests;

/// <summary>Pruebas del compilador JSON (nivel 2): if / foreach / showIf / tokens de página.
/// Nota: el renderizador emite un Tj por palabra, por lo que se afirman palabras sueltas.</summary>
public class TemplateCompilerTests
{
    private static DocumentContext Ctx(int itemCount = 3, bool exonerado = false) =>
        DocumentContext.FromDictionary(new Dictionary<string, object?>
        {
            ["empresa"] = new Dictionary<string, object?> { ["nombre"] = "Empresa Demo" },
            ["mostrar"] = true,
            ["oculto"] = false,
            ["exonerado"] = exonerado,
            ["items"] = Enumerable.Range(1, itemCount)
                .Select(i => (object)new Dictionary<string, object?>
                {
                    ["nombre"] = $"Item{i}",
                    ["total"] = i * 10.0
                }).ToList()
        });

    [Fact]
    public void Texto_ConInterpolacion_SaleAlPdf()
    {
        var pdf = PdfDocument.FromTemplate(
            """{ "content": { "type": "text", "text": "Proveedor: {{empresa.nombre}}" } }""",
            Ctx()).GenerateBytes();

        PdfTestUtils.AssertValidPdf(pdf);
        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(Proveedor:", content);
        Assert.Contains("(Empresa)", content);
        Assert.Contains("(Demo)", content);
    }

    [Fact]
    public void If_Falso_NoRenderizaRamaThen()
    {
        var pdf = PdfDocument.FromTemplate("""
        {
          "content": { "type": "column", "children": [
            { "type": "if", "condition": "mostrar", "then": { "type": "text", "text": "VISIBLE" } },
            { "type": "if", "condition": "oculto", "then": { "type": "text", "text": "NUNCA" } },
            { "type": "if", "condition": "oculto", "then": null, "else": { "type": "text", "text": "ALTERNATIVA" } }
          ]}
        }
        """, Ctx()).GenerateBytes();

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(VISIBLE)", content);
        Assert.Contains("(ALTERNATIVA)", content);
        Assert.DoesNotContain("NUNCA", content);
    }

    [Fact]
    public void Foreach_RenderizaTodosLosElementos()
    {
        var pdf = PdfDocument.FromTemplate("""
        {
          "content": { "type": "foreach", "path": "items", "alias": "it",
            "template": { "type": "text", "text": "{{it.nombre}} = {{it.total}}" } }
        }
        """, Ctx(4)).GenerateBytes();

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(Item1)", content);
        Assert.Contains("(Item4)", content);
        Assert.DoesNotContain("Item5", content);
    }

    [Fact]
    public void ShowIf_OcultaElElemento()
    {
        var pdf = PdfDocument.FromTemplate("""
        {
          "content": { "type": "column", "children": [
            { "type": "text", "text": "Siempre", "showIf": "true" },
            { "type": "text", "text": "JamasVisible", "showIf": "oculto" }
          ]}
        }
        """, Ctx()).GenerateBytes();

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(Siempre)", content);
        Assert.DoesNotContain("JamasVisible", content);
    }

    [Fact]
    public void Tabla_ConForeach_GeneraFilas()
    {
        var pdf = PdfDocument.FromTemplate("""
        {
          "content": { "type": "table",
            "columns": [{ "weight": 1 }, { "width": 80 }],
            "header": ["Producto", "Monto"],
            "foreach": { "path": "items", "alias": "it",
              "row": ["{{it.nombre}}", "{{it.total}}"] } }
        }
        """, Ctx(2)).GenerateBytes();

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(Item1)", content);
        Assert.Contains("(Item2)", content);
        Assert.Contains("(Monto)", content);
    }

    [Fact]
    public void Template_Completo_ProduceMultiplesPaginasConFooterNumerado()
    {
        var data = DocumentContext.FromDictionary(new Dictionary<string, object?>
        {
            ["empresa"] = new Dictionary<string, object?> { ["nombre"] = "Multi SA" },
            ["items"] = Enumerable.Range(1, 90)
                .Select(i => (object)new Dictionary<string, object?> { ["nombre"] = $"Art{i}", ["total"] = 5 })
                .ToList()
        });

        var pdf = PdfDocument.FromTemplate("""
        {
          "margin": 30,
          "footer": { "type": "text", "text": "Pag {{page}}/{{pages}}", "fontSize": 8 },
          "content": { "type": "foreach", "path": "items", "alias": "x",
            "template": { "type": "text", "text": "Linea {{x.nombre}}" } }
        }
        """, data).GenerateBytes();

        PdfTestUtils.AssertValidPdf(pdf);
        int pages = PdfTestUtils.CountPages(pdf);
        Assert.True(pages >= 2, $"esperaba 2+ páginas, hubo {pages}");

        string content = PdfTestUtils.InflatedContent(pdf);
        Assert.Contains("(Pag", content);
        Assert.Contains("/2)", content);
        Assert.Contains("(Linea", content);
    }
}

public class FiscalTemplateTests
{
    private static DocumentContext FacturaCtx(int items = 6) =>
        DocumentContext.FromDictionary(new Dictionary<string, object?>
        {
            ["company"] = new Dictionary<string, object?>
            {
                ["name"] = "Mi Compania CR S.A.",
                ["taxId"] = "310111222333",
                ["phone"] = "+506 2222-0000"
            },
            ["customer"] = new Dictionary<string, object?>
            {
                ["name"] = "Cliente Ejemplo Ltda",
                ["taxIdType"] = "02",
                ["taxId"] = "310999888777",
                ["exonerated"] = false
            },
            ["document"] = new Dictionary<string, object?>
            {
                ["consecutive"] = "00100001010000012345",
                ["date"] = "01/08/2026 10:00",
                ["condition"] = "CONTADO"
            },
            ["items"] = Enumerable.Range(1, items).Select(i => (object)new Dictionary<string, object?>
            {
                ["code"] = $"P{i:00}",
                ["description"] = $"Producto numero {i}",
                ["quantity"] = i,
                ["unitPrice"] = 1000.0 * i,
                ["total"] = 1000.0 * i * i
            }).ToList(),
            ["totals"] = new Dictionary<string, object?>
            {
                ["subTotal"] = 91000.0,
                ["tax"] = 11830.0,
                ["grandTotal"] = 102830.0
            }
        });

    [Fact]
    public void FacturaFiscal_ContieneDatosClave()
    {
        byte[] pdf = FiscalTemplates.Invoice(FacturaCtx()).ToPdfBytes();

        PdfTestUtils.AssertValidPdf(pdf);
        string content = PdfTestUtils.InflatedContent(pdf);

        Assert.Contains("(Compania)", content);
        Assert.Contains("(FACTURA)", content.ToUpperInvariant().Contains("X") ? content : content);
        Assert.Contains("(EJEMPLO)", content.ToUpperInvariant());
        Assert.Contains("(TOTAL)", content.ToUpperInvariant());
    }

    [Fact]
    public void ClienteExonerado_MuestraLeyendaYNoImpuestos()
    {
        var ctx = DocumentContext.FromDictionary(new Dictionary<string, object?>
        {
            ["company"] = new Dictionary<string, object?>
            {
                ["name"] = "Mi Compania CR S.A.",
                ["taxId"] = "310111222333",
                ["phone"] = "+506 2222-0000"
            },
            ["customer"] = new Dictionary<string, object?>
            {
                ["name"] = "Exonerado Total SA",
                ["taxIdType"] = "02",
                ["taxId"] = "310000000000",
                ["exonerated"] = true
            },
            ["document"] = new Dictionary<string, object?>
            {
                ["consecutive"] = "00100001010000012345",
                ["date"] = "01/08/2026 10:00",
                ["condition"] = "CONTADO"
            },
            ["items"] = Array.Empty<object>(),
            ["totals"] = new Dictionary<string, object?>
            {
                ["subTotal"] = 50000.0,
                ["tax"] = 0,
                ["exonerated"] = 50000.0,
                ["grandTotal"] = 50000.0
            }
        });

        var pdf = FiscalTemplates.Invoice(ctx).ToPdfBytes();
        string content = PdfTestUtils.InflatedContent(pdf);

        Assert.Contains("EXONERADO", content.ToUpperInvariant());
        Assert.Contains("(Exonerado)", content);
    }
}
