using SAE.Pdf;
using SAE.Pdf.Data;
using SAE.Pdf.Fiscal;

static Dictionary<string, object?> BaseData() => new()
{
    ["company"] = new Dictionary<string, object?>
    {
        ["name"] = "Distribuidora Sur Verde S.R.L.",
        ["taxId"] = "310123456789",
        ["phone"] = "+506 4000-1234",
        ["email"] = "ventas@surverde.cr",
        ["address"] = "San José, Desamparados, 100 mts sur del parque"
    },
    ["customer"] = new Dictionary<string, object?>
    {
        ["name"] = "Supermercado La Colina Ltda.",
        ["taxIdType"] = "02",
        ["taxId"] = "310987654321",
        ["email"] = "pagos@lacolina.cr",
        ["phone"] = "+506 2555-7788"
    },
    ["document"] = new Dictionary<string, object?>
    {
        ["consecutive"] = "00100001010000020261",
        ["key"] = "50624082600031012345678900100001010000020261102491653",
        ["date"] = DateTime.Now.ToString("dd/MM/yyyy HH:mm"),
        ["condition"] = "CREDITO",
        ["creditDays"] = 30,
        ["paymentMethod"] = "Transferencia",
        ["seller"] = "Ana Rodríguez",
        ["currency"] = "CRC"
    },
    ["totals"] = new Dictionary<string, object?>
    {
        ["subTotal"] = 0m, ["discount"] = 0m, ["tax"] = 0m,
        ["exonerated"] = 0m, ["grandTotal"] = 0m
    },
    ["notes"] = new Dictionary<string, object?>
    {
        ["text"] = "Documento generado por SAE.LITE como muestra del motor SAE.Pdf."
    }
};

static List<object> MakeItems(int count) =>
    Enumerable.Range(1, count).Select(i => (object)new Dictionary<string, object?>
    {
        ["code"] = $"ART-{i:0000}",
        ["cabys"] = $"01112000{i:00}90",
        ["description"] = i % 7 == 0
            ? "Producto con descripción suficientemente larga para probar el ajuste de texto en varias líneas dentro de la celda"
            : $"Producto genérico {i}",
        ["unit"] = i % 3 == 0 ? "KG" : "UNI",
        ["quantity"] = (decimal)((i % 4 + 1) * (i % 2 == 0 ? 2.5 : 1)),
        ["unitPrice"] = 1500m + i * 137.25m,
        ["total"] = Math.Round(((decimal)(i % 4 + 1)) * ((decimal)(i % 2 == 0 ? 2.5m : 1m)) * (1500m + i * 137.25m), 2)
    }).ToList();

static void CloseTotals(Dictionary<string, object?> data, int itemCount)
{
    var items = (List<object>)data["items"]!;
    decimal subTotal = items.Cast<Dictionary<string, object?>>()
        .Sum(i => Convert.ToDecimal(i["unitPrice"]) * Convert.ToDecimal(i["quantity"]));
    decimal discount = itemCount > 10 ? 12500.75m : 0m;
    decimal taxBase = subTotal - discount;
    decimal tax = Math.Round(taxBase * 0.13m, 2);
    data["totals"] = new Dictionary<string, object?>
    {
        ["subTotal"] = subTotal, ["discount"] = discount, ["tax"] = tax,
        ["exonerated"] = 0m, ["grandTotal"] = taxBase + tax
    };
}

Console.WriteLine("Generando PDFs de demostración con SAE.Pdf...");

var options = new FiscalTemplateOptions
{
    LegalCaption = "Autorizada mediante la resolución DGT-R-48-2016. Consulte el documento en https://api.hacienda.go.cr",
    ShowCabys = true,
    ShowSeller = true
};

// 1. Factura multipágina (42 items + QR)
var data = BaseData();
data["items"] = MakeItems(42);
CloseTotals(data, 42);
FiscalTemplates.Invoice(DocumentContext.FromDictionary(data), options)
    .Titled("Factura electrónica - multipágina")
    .SaveAs("demo-factura-multipagina.pdf");

// 2. Factura simple (5 items)
var simple = BaseData();
simple["items"] = MakeItems(5);
CloseTotals(simple, 5);
FiscalTemplates.Invoice(DocumentContext.FromDictionary(simple), options)
    .Titled("Factura electrónica")
    .SaveAs("demo-factura-simple.pdf");

// 3. Nota de crédito
FiscalTemplates.CreditNote(DocumentContext.FromDictionary(simple), options)
    .Titled("Nota de crédito")
    .SaveAs("demo-nota-credito.pdf");

// 4. Comprobante de exoneración
var exon = BaseData();
exon["items"] = MakeItems(4);
CloseTotals(exon, 4);
exon["exoneration"] = new Dictionary<string, object?>
{
    ["number"] = "EXON-2026-0042",
    ["institution"] = "Ministerio de Salud",
    ["percentage"] = 100,
    ["date"] = "15/08/2026"
};
var exonTotals = (Dictionary<string, object?>)exon["totals"]!;
var exonSub = (decimal)exonTotals["subTotal"]!;
exon["totals"] = new Dictionary<string, object?>
{
    ["subTotal"] = exonSub, ["discount"] = 0m, ["tax"] = 0m,
    ["exonerated"] = exonSub, ["grandTotal"] = exonSub
};
FiscalTemplates.ExonerationProof(DocumentContext.FromDictionary(exon), options)
    .Titled("Comprobante de exoneración")
    .SaveAs("demo-exoneracion.pdf");

// 5. Cotización / proforma
var quote = BaseData();
quote["items"] = MakeItems(6);
CloseTotals(quote, 6);
quote["quote"] = new Dictionary<string, object?> { ["validDays"] = 15 };
FiscalTemplates.Quote(DocumentContext.FromDictionary(quote), options)
    .Titled("Cotización")
    .SaveAs("demo-cotizacion.pdf");

// 6. Orden de compra
var order = BaseData();
order["items"] = MakeItems(8);
CloseTotals(order, 8);
order["order"] = new Dictionary<string, object?>
{
    ["delivery"] = "San José, bodega central — 5 días hábiles",
    ["terms"] = "Pago contra entrega"
};
FiscalTemplates.PurchaseOrder(DocumentContext.FromDictionary(order), options)
    .Titled("Orden de compra")
    .SaveAs("demo-orden-compra.pdf");

// 7. Factura de exportación (USD)
var export = BaseData();
export["items"] = MakeItems(7);
CloseTotals(export, 7);
export["export"] = new Dictionary<string, object?>
{
    ["incoterm"] = "FOB",
    ["destination"] = "Panamá, Puerto Balboa",
    ["dua"] = "005-2026-778899",
    ["mode"] = "Marítimo",
    ["grossWeight"] = "1,250.00 KG"
};
var exportOptions = new FiscalTemplateOptions
{
    CurrencySymbol = "USD ",
    ShowCabys = true,
    ShowSeller = true
};
FiscalTemplates.ExportInvoice(DocumentContext.FromDictionary(export), exportOptions)
    .Titled("Factura de exportación")
    .SaveAs("demo-factura-exportacion.pdf");

// 8. Tiquete térmico (con QR)
FiscalTemplates.Receipt(DocumentContext.FromDictionary(data), options)
    .Titled("Tiquete electrónico")
    .SaveAs("demo-tiquete-termico.pdf");

// 9. Template JSON (nivel Studio)
PdfDocument.FromTemplate(FiscalTemplateJsons.Invoice, DocumentContext.FromDictionary(simple))
    .Titled("Factura SAE Studio")
    .Generate("demo-template-json.pdf");

// 10. Factura con marca de agua "COPIA"
var copy = BaseData();
copy["items"] = MakeItems(6);
CloseTotals(copy, 6);
var copyOpts = new FiscalTemplateOptions
{
    ShowCabys = true,
    WatermarkText = "COPIA",
    WatermarkOpacity = 0.30,
    WatermarkRotation = 45,
    WatermarkColor = "#B23A3A"
};
FiscalTemplates.Invoice(DocumentContext.FromDictionary(copy), copyOpts)
    .Titled("Factura (copia)")
    .SaveAs("demo-copia-marca-agua.pdf");

Console.WriteLine("Listo:");
foreach (var file in Directory.GetFiles(".", "demo-*.pdf").OrderBy(f => f))
    Console.WriteLine($"  {Path.GetFileName(file)} ({new FileInfo(file).Length:N0} bytes)");
