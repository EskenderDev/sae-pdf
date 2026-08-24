using System.Globalization;
using SAE.Pdf.Core;
using SAE.Pdf.Data;

namespace SAE.Pdf.Fiscal;

/// <summary>
/// Plantillas fiscales y comerciales para Costa Rica con un diseño profesional:
/// factura, nota de crédito/débito, comprobante de exoneración, cotización,
/// orden de compra, factura de exportación y tiquete electrónico.
/// Incluye código QR del documento generado internamente (sin dependencias).
/// </summary>
public static class FiscalTemplates
{
    // ---------- paleta profesional ----------
    private static readonly Color Primary = Color.FromHex("#1F3B57");
    private static readonly Color Accent = Color.FromHex("#2F6690");
    private static readonly Color LightBg = Color.FromHex("#F4F7FA");
    private static readonly Color BorderGray = Color.FromHex("#D7DEE5");
    private static readonly Color Muted = Color.FromHex("#64748B");
    private static readonly Color ExemptBg = Color.FromHex("#FFF8E1");
    private static readonly Color Danger = Color.FromHex("#B23A3A");
    private static readonly Color White = Color.FromHex("#FFFFFF");

    // ---------- entrada pública ----------

    public static DocumentModel Invoice(DocumentContext ctx, FiscalTemplateOptions? options = null) =>
        CommercialDocument(ctx, FiscalDocumentKind.Invoice, options);

    public static DocumentModel CreditNote(DocumentContext ctx, FiscalTemplateOptions? options = null) =>
        CommercialDocument(ctx, FiscalDocumentKind.CreditNote, options);

    public static DocumentModel DebitNote(DocumentContext ctx, FiscalTemplateOptions? options = null) =>
        CommercialDocument(ctx, FiscalDocumentKind.DebitNote, options);

    public static DocumentModel ExonerationProof(DocumentContext ctx, FiscalTemplateOptions? options = null) =>
        CommercialDocument(ctx, FiscalDocumentKind.Exoneration, options);

    public static DocumentModel Quote(DocumentContext ctx, FiscalTemplateOptions? options = null) =>
        CommercialDocument(ctx, FiscalDocumentKind.Quote, options);

    public static DocumentModel PurchaseOrder(DocumentContext ctx, FiscalTemplateOptions? options = null) =>
        CommercialDocument(ctx, FiscalDocumentKind.PurchaseOrder, options);

    public static DocumentModel ExportInvoice(DocumentContext ctx, FiscalTemplateOptions? options = null) =>
        CommercialDocument(ctx, FiscalDocumentKind.ExportInvoice, options);

    public static DocumentModel Receipt(DocumentContext ctx, FiscalTemplateOptions? options = null) =>
        ThermalReceipt(ctx, options);

    private static string TitleOf(FiscalDocumentKind kind) => kind switch
    {
        FiscalDocumentKind.Invoice => "FACTURA ELECTRÓNICA",
        FiscalDocumentKind.CreditNote => "NOTA DE CRÉDITO",
        FiscalDocumentKind.DebitNote => "NOTA DE DÉBITO",
        FiscalDocumentKind.Exoneration => "COMPROBANTE DE EXONERACIÓN",
        FiscalDocumentKind.Quote => "COTIZACIÓN",
        FiscalDocumentKind.PurchaseOrder => "ORDEN DE COMPRA",
        FiscalDocumentKind.ExportInvoice => "FACTURA DE EXPORTACIÓN",
        _ => "TIQUETE ELECTRÓNICO"
    };

    private static bool IsFiscal(FiscalDocumentKind kind) => kind is
        FiscalDocumentKind.Invoice or FiscalDocumentKind.CreditNote or FiscalDocumentKind.DebitNote
        or FiscalDocumentKind.Exoneration or FiscalDocumentKind.ExportInvoice;

    // ---------- documento comercial (A4) ----------

    private static DocumentModel CommercialDocument(
        DocumentContext ctx, FiscalDocumentKind kind, FiscalTemplateOptions? options)
    {
        var opt = options ?? new FiscalTemplateOptions();
        string money = opt.CurrencySymbol;
        string title = TitleOf(kind);

        return PdfDocument.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(34);
                ApplyWatermark(page, opt);

                page.Header(header => header.Column(h =>
                {
                    h.Spacing(6);

                    h.Item().Line(Primary, 3);

                    h.Item().Row(row =>
                    {
                        row.Spacing(12);

                        row.RelativeItem().Column(company =>
                        {
                            company.Spacing(2);
                            company.Item().Text(t => t.Span(ctx.GetString(FiscalFields.CompanyName))
                                .Bold().FontSize(14).Color(Primary));
                            if (ctx.Evaluate(FiscalFields.CompanyAddress))
                            {
                                company.Item().Text(t => t.Span(ctx.GetString(FiscalFields.CompanyAddress))
                                    .FontSize(8).Color(Muted));
                            }
                            company.Item().Text(t =>
                            {
                                t.Span($"Cédula jurídica: {ctx.GetString(FiscalFields.CompanyTaxId)}").FontSize(8).Color(Muted);
                                if (ctx.Evaluate(FiscalFields.CompanyPhone))
                                    t.Span($"   Tel: {ctx.GetString(FiscalFields.CompanyPhone)}").FontSize(8).Color(Muted);
                                if (ctx.Evaluate(FiscalFields.CompanyEmail))
                                    t.Span($"   {ctx.GetString(FiscalFields.CompanyEmail)}").FontSize(8).Color(Muted);
                            });
                        });

                        row.ConstantItem(210).Column(banner =>
                        {
                            banner.Item().Background(Primary).Padding(8).Column(b =>
                            {
                                b.Item().Text(t => t.Span(title).Bold().FontSize(12).Color(White));
                                b.Item().Text(t => t.Span(ctx.GetString(FiscalFields.DocConsecutive)).FontSize(9).Color(White));
                            });
                        });
                    });

                    h.Item().Background(LightBg).Padding(8, 6).Row(meta =>
                    {
                        meta.Spacing(18);
                        Meta(meta.RelativeItem(), "FECHA", ctx.GetString(FiscalFields.DocDate));
                        Meta(meta.RelativeItem(), "CONDICIÓN", ctx.GetString(FiscalFields.DocCondition, "CONTADO"));
                        if (opt.ShowPaymentMethod && ctx.Evaluate(FiscalFields.DocPaymentMethod))
                            Meta(meta.RelativeItem(), "MEDIO DE PAGO", ctx.GetString(FiscalFields.DocPaymentMethod));
                        if (opt.ShowSeller && ctx.Evaluate(FiscalFields.DocSeller))
                            Meta(meta.RelativeItem(), "VENDEDOR", ctx.GetString(FiscalFields.DocSeller));
                        if (kind == FiscalDocumentKind.ExportInvoice)
                        {
                            Meta(meta.RelativeItem(), "INCOTERM", ctx.GetString(FiscalFields.ExportIncoterm));
                            Meta(meta.RelativeItem(), "DUA", ctx.GetString(FiscalFields.ExportDua));
                        }
                    });
                }));

                page.Content(content => content.PaddingVertical(8).Column(col =>
                {
                    col.Spacing(10);

                    // ---------- cliente ----------
                    col.Item().Border(1, BorderGray).Padding(8).Column(cust =>
                    {
                        cust.Item().Text(t => t.Span("CLIENTE").Bold().FontSize(7.5).Color(Primary));
                        cust.Item().Text(t => t.Span(ctx.GetString(FiscalFields.CustomerName)).Bold().FontSize(11));
                        cust.Item().Text(t =>
                        {
                            var idType = TaxIdTypeLabel(ctx.GetString(FiscalFields.CustomerTaxIdType));
                            t.Span($"{idType}: {ctx.GetString(FiscalFields.CustomerTaxId)}   ").FontSize(8.5).Color(Muted);
                            if (ctx.Evaluate(FiscalFields.CustomerPhone))
                                t.Span($"Tel: {ctx.GetString(FiscalFields.CustomerPhone)}   ").FontSize(8.5).Color(Muted);
                            if (ctx.Evaluate(FiscalFields.CustomerEmail))
                                t.Span($"Correo: {ctx.GetString(FiscalFields.CustomerEmail)}").FontSize(8.5).Color(Muted);
                        });
                    });

                    // ---------- exoneración ----------
                    if (kind == FiscalDocumentKind.Exoneration)
                    {
                        col.Item().Background(ExemptBg).Border(1, "#E0C978").Padding(8).Column(ex =>
                        {
                            ex.Item().Text(t => t.Span("AUTORIZACIÓN DE EXONERACIÓN").Bold().FontSize(8).Color(Primary));
                            ex.Item().Text(t =>
                            {
                                t.Span($"N° {ctx.GetString(FiscalFields.ExonerationNumber)}   ").FontSize(8.5);
                                t.Span($"Institución: {ctx.GetString(FiscalFields.ExonerationInstitution)}   ").FontSize(8.5);
                                t.Span($"Porcentaje: {ctx.GetString(FiscalFields.ExonerationPercentage)}%").FontSize(8.5);
                            });
                        });
                    }

                    // ---------- exportación ----------
                    if (kind == FiscalDocumentKind.ExportInvoice)
                    {
                        col.Item().Background(LightBg).Padding(8).Column(ex =>
                        {
                            ex.Item().Text(t => t.Span("DATOS DE EXPORTACIÓN").Bold().FontSize(8).Color(Primary));
                            ex.Item().Text(t =>
                            {
                                t.Span($"Destino: {ctx.GetString(FiscalFields.ExportDestination)}   ").FontSize(8.5);
                                t.Span($"Incoterm: {ctx.GetString(FiscalFields.ExportIncoterm)}   ").FontSize(8.5);
                                t.Span($"Medio: {ctx.GetString(FiscalFields.ExportMode)}").FontSize(8.5);
                            });
                        });
                    }

                    // ---------- tabla de artículos ----------
                    col.Item().Table(table =>
                    {
                        table.Columns(cols =>
                        {
                            cols.ConstantColumn(52);
                            cols.RelativeColumn();
                            if (opt.ShowCabys) cols.ConstantColumn(58);
                            if (opt.ShowUnitColumn) cols.ConstantColumn(38);
                            cols.ConstantColumn(46);
                            cols.ConstantColumn(62);
                            cols.ConstantColumn(72);
                        });

                        table.HeaderBackground("#EEF2F6");
                        table.Grid(true);
                        table.CellPadding(4);

                        table.Header(h =>
                        {
                            h.Cell().Text(t => t.Span("Código").Bold().FontSize(8).Color(Primary));
                            h.Cell().Text(t => t.Span("Descripción").Bold().FontSize(8).Color(Primary));
                            if (opt.ShowCabys) h.Cell().Text(t => t.Span("CABYS").Bold().FontSize(7).Color(Primary));
                            if (opt.ShowUnitColumn) h.Cell().Text(t => t.Span("Unidad").Bold().FontSize(8).Color(Primary));
                            h.Cell().Text(t => t.Span("Cant.").Bold().FontSize(8).Color(Primary).AlignRight());
                            h.Cell().Text(t => t.Span("P. Unit").Bold().FontSize(8).Color(Primary).AlignRight());
                            h.Cell().Text(t => t.Span("Total").Bold().FontSize(8).Color(Primary).AlignRight());
                        });

                        foreachItem(ctx, item =>
                        {
                            table.Item(cells =>
                            {
                                cells.Cell().Text(t => t.Span(item.GetString("code")).FontSize(8));
                                cells.Cell().Text(t => t.Span(item.GetString("description")).FontSize(8));
                                if (opt.ShowCabys)
                                    cells.Cell().Text(t => t.Span(item.GetString("cabys")).FontSize(7));
                                if (opt.ShowUnitColumn)
                                    cells.Cell().Text(t => t.Span(item.GetString("unit")).FontSize(8));
                                cells.Cell().Text(t => t.Span(TrimNum(item.GetString("quantity", ""))).FontSize(8).AlignRight());
                                cells.Cell().Text(t => t.Span(money + item.GetString("unitPrice")).FontSize(8).AlignRight());
                                cells.Cell().Text(t => t.Span(money + item.GetString("total")).FontSize(8).AlignRight());
                            });
                        });
                    });

                    // ---------- notas ----------
                    if (ctx.Evaluate(FiscalFields.DocNotes))
                    {
                        col.Item().Border(1, BorderGray).Padding(8).Column(notesCol =>
                        {
                            notesCol.Item().Text(t => t.Span("OBSERVACIONES").Bold().FontSize(7.5).Color(Muted));
                            notesCol.Item().Text(t => t.Span(ctx.GetString(FiscalFields.DocNotes)).FontSize(8.5));
                        });
                    }

                    // ---------- validez (cotización / orden) ----------
                    if (kind == FiscalDocumentKind.Quote && ctx.Evaluate(FiscalFields.QuoteValidDays))
                    {
                        col.Item().Text(t => t.Span($"Cotización válida por {ctx.GetString(FiscalFields.QuoteValidDays)} días a partir de la fecha de emisión.")
                            .FontSize(8).Color(Muted));
                    }
                    if (kind == FiscalDocumentKind.PurchaseOrder && ctx.Evaluate(FiscalFields.OrderDelivery))
                    {
                        col.Item().Text(t => t.Span($"Entrega: {ctx.GetString(FiscalFields.OrderDelivery)}").FontSize(8.5));
                    }

                    // ---------- totales + QR ----------
                    col.Item().Row(r =>
                    {
                        r.Spacing(16);

                        r.RelativeItem().Column(left =>
                        {
                            left.Spacing(8);

                            if (IsFiscal(kind) && opt.ShowQr)
                                QrBlock(left, ctx, opt);

                            if (!IsFiscal(kind))
                            {
                                left.Item().Text(t => t.Span("Documento no fiscal, no válido como factura electrónica.")
                                    .FontSize(7.5).Color(Muted).Italic());
                            }
                        });

                        r.ConstantItem(240).Column(tot =>
                        {
                            tot.Spacing(3);

                            MoneyRow(tot, "Subtotal", money + ctx.GetString(FiscalFields.TotalsSubtotal));

                            if (ctx.Evaluate($"{FiscalFields.TotalsDiscount} > 0"))
                            {
                                tot.Item().Row(dr =>
                                {
                                    dr.RelativeItem().Text(t => t.Span("Descuento").FontSize(9).Color(Danger));
                                    dr.ConstantItem(110).Text(t => t.Span(money + ctx.GetString(FiscalFields.TotalsDiscount))
                                        .Bold().FontSize(9).Color(Danger).AlignRight());
                                });
                            }

                            MoneyRow(tot, "Impuesto", money + ctx.GetString(FiscalFields.TotalsTax));

                            if (ctx.Evaluate($"{FiscalFields.TotalsExonerated} > 0"))
                            {
                                tot.Item().Background(ExemptBg).Padding(4, 2).Row(er =>
                                {
                                    er.RelativeItem().Text(t => t.Span("Exonerado").Italic().FontSize(9));
                                    er.ConstantItem(106).Text(t => t.Span(money + ctx.GetString(FiscalFields.TotalsExonerated))
                                        .Italic().FontSize(9).AlignRight());
                                });
                            }

                            tot.Item().PaddingTop(4).Line(Primary, 1.2);

                            tot.Item().Background(Primary).Padding(6, 4).Row(tr =>
                            {
                                tr.RelativeItem().Text(t => t.Span("TOTAL").Bold().FontSize(11).Color(White));
                                tr.ConstantItem(120).Text(t => t.Span(money + ctx.GetString(FiscalFields.TotalsGrand))
                                    .Bold().FontSize(11).Color(White).AlignRight());
                            });
                        });
                    });
                }));

                page.Footer(footer => footer.Column(f =>
                {
                    f.Item().Line(BorderGray, 1);
                    f.Item().PaddingTop(3).Row(r =>
                    {
                        r.RelativeItem().Text(t =>
                        {
                            if (!string.IsNullOrEmpty(opt.LegalCaption))
                                t.Span(opt.LegalCaption).FontSize(7).Color(Muted);
                        });
                        r.ConstantItem(95).Text(t => t.Span("Página {{page}} de {{pages}}")
                            .FontSize(7.5).Color(Muted).AlignRight());
                    });
                }));
            });
        }).Model;
    }

    // ---------- helpers de layout ----------

    private static void ApplyWatermark(PageDescriptor page, FiscalTemplateOptions opt)
    {
        if (!string.IsNullOrEmpty(opt.WatermarkText))
        {
            page.WatermarkText(opt.WatermarkText, opt.WatermarkFontSize, opt.WatermarkColor,
                opt.WatermarkOpacity, opt.WatermarkRotation);
        }
        else if (!string.IsNullOrEmpty(opt.WatermarkImagePath))
        {
            page.WatermarkImage(opt.WatermarkImagePath, opt.WatermarkOpacity);
        }
    }

    private static void Meta(Container box, string label, string value)
    {        box.Column(c =>
        {
            c.Item().Text(t => t.Span(label).FontSize(6.5).Color(Muted));
            c.Item().Text(t => t.Span(string.IsNullOrWhiteSpace(value) ? "-" : value).FontSize(9));
        });
    }

    private static void MoneyRow(ColumnDescriptor col, string label, string value)
    {
        col.Item().Row(r =>
        {
            r.RelativeItem().Text(t => t.Span(label).FontSize(9));
            r.ConstantItem(110).Text(t => t.Span(value).FontSize(9).AlignRight());
        });
    }

    private static void QrBlock(ColumnDescriptor col, DocumentContext ctx, FiscalTemplateOptions opt)
    {
        string content = opt.QrContent ?? ctx.GetString(FiscalFields.DocKey);
        if (string.IsNullOrWhiteSpace(content)) return;

        var image = QrCode.ToImage(content, moduleScale: 4, quietZone: 4, ecc: QrErrorCorrectionLevel.Medium);

        col.Item().Row(qr =>
        {
            qr.Spacing(10);
            qr.ConstantItem(opt.QrSize).Border(1, BorderGray).Padding(4).Image(image);
            qr.RelativeItem().Column(info =>
            {
                info.Spacing(2);
                info.Item().Text(t => t.Span("VERIFICACIÓN ELECTRÓNICA").Bold().FontSize(8).Color(Primary));
                info.Item().Text(t => t.Span("Escanee este código para validar la autenticidad del documento en hacienda.go.cr.")
                    .FontSize(7.5).Color(Muted));
                info.Item().Text(t => t.Span($"Clave: {ctx.GetString(FiscalFields.DocKey)}").FontSize(6.5).Color(Muted));
            });
        });
    }

    private static string TrimNum(string value)
    {
        if (double.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var d))
            return d.ToString("0.###", CultureInfo.InvariantCulture);
        return value;
    }

    private static void foreachItem(DocumentContext ctx, Action<DocumentContext> body)
    {
        var items = ctx.Resolve(FiscalFields.Items);
        int count = items switch
        {
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Array } a => a.GetArrayLength(),
            System.Collections.ICollection c => c.Count,
            System.Collections.IEnumerable e and not string => e.Cast<object?>().Count(),
            _ => 0
        };

        for (int i = 0; i < count; i++)
        {
            var raw = ElementAt(items, i);
            if (raw is null) continue;
            body(ItemContext(raw));
        }

        static object? ElementAt(object? v, int index) => v switch
        {
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Array } a =>
                a.EnumerateArray().ElementAtOrDefault(index),
            System.Collections.IList l => index < l.Count ? l[index] : null,
            System.Collections.IEnumerable e and not string => e.Cast<object?>().ElementAtOrDefault(index),
            _ => null
        };
    }

    private static DocumentContext ItemContext(object raw)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        if (raw is System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Object } obj)
        {
            foreach (var p in obj.EnumerateObject())
                dict[p.Name] = p.Value;
        }
        else if (raw is IDictionary<string, object?> d)
        {
            foreach (var p in d)
                dict[p.Key] = p.Value;
        }

        return new DocumentContext(dict);
    }

    private static string TaxIdTypeLabel(string? code) => code?.Trim() switch
    {
        "01" or "fisica" or "Física" or "FISICA" => "Cédula física",
        "02" or "juridica" or "Jurídica" or "JURIDICA" => "Cédula jurídica",
        "03" => "DIMEX",
        "04" => "NIT",
        _ => "Identificación"
    };

    // ---------- tiquete térmico ----------

    private static DocumentModel ThermalReceipt(DocumentContext ctx, FiscalTemplateOptions? options)
    {
        var opt = options ?? new FiscalTemplateOptions();
        string money = opt.CurrencySymbol;

        double itemHeight = ItemCount(ctx) * 22;

        return PdfDocument.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(new PageSize(226.77, Math.Max(420, 300 + itemHeight)));
                page.Margin(12);
                ApplyWatermark(page, opt);

                page.Content(content => content.Column(col =>
                {
                    col.Spacing(3);

                    col.Item().Text(t => t.Span(ctx.GetString(FiscalFields.CompanyName))
                        .Bold().FontSize(11).AlignCenter());
                    col.Item().Text(t => t.Span($"Céd. jur.: {ctx.GetString(FiscalFields.CompanyTaxId)}")
                        .FontSize(7).AlignCenter());
                    col.Item().Text(t => t.Span(TitleOf(FiscalDocumentKind.Receipt))
                        .Bold().FontSize(9).AlignCenter());
                    col.Item().Line(Color.Black, 0.5);

                    col.Item().Text(t => t.Span(ctx.GetString(FiscalFields.DocConsecutive)).FontSize(8).AlignCenter());
                    col.Item().Text(t => t.Span(ctx.GetString(FiscalFields.DocDate)).FontSize(7).AlignCenter());

                    col.Item().Line(Color.Black, 0.5);
                    col.Item().Text(t =>
                    {
                        t.Span("Cliente: ").FontSize(7.5);
                        t.Span(ctx.GetString(FiscalFields.CustomerName)).Bold().FontSize(7.5);
                    });

                    foreachItem(ctx, item =>
                    {
                        col.Item().Column(line =>
                        {
                            line.Item().Text(t => t.Span(item.GetString("description")).FontSize(8));
                            line.Item().Row(r =>
                            {
                                r.RelativeItem().Text(t =>
                                {
                                    t.Span($"  {TrimNum(item.GetString("quantity", ""))} x ").FontSize(7.5);
                                    t.Span(money + item.GetString("unitPrice")).FontSize(7.5);
                                });
                                r.ConstantItem(60).Text(t => t
                                    .Span(money + item.GetString("total"))
                                    .Bold().FontSize(7.5).AlignRight());
                            });
                        });
                    });

                    col.Item().Line(Color.Black, 0.5);

                    ReceiptLine(col, "Subtotal", money + ctx.GetString(FiscalFields.TotalsSubtotal));

                    if (ctx.Evaluate($"{FiscalFields.TotalsDiscount} > 0"))
                    {
                        col.Item().Text(t => t.Span($"Descuento: {money}{ctx.GetString(FiscalFields.TotalsDiscount)}")
                            .FontSize(7.5));
                    }

                    ReceiptLine(col, "IVA", money + ctx.GetString(FiscalFields.TotalsTax));

                    col.Item().PaddingTop(2).Row(r =>
                    {
                        r.RelativeItem().Text(t => t.Span("TOTAL").Bold().FontSize(9));
                        r.ConstantItem(72).Text(t => t
                            .Span(money + ctx.GetString(FiscalFields.TotalsGrand))
                            .Bold().FontSize(9).AlignRight());
                    });

                    col.Item().PaddingTop(4).Text(t => t.Span("¡Gracias por su compra!").FontSize(8).AlignCenter());

                    if (opt.ShowQr && ctx.Evaluate(FiscalFields.DocKey))
                    {
                        string content = opt.QrContent ?? ctx.GetString(FiscalFields.DocKey);
                        col.Item().PaddingTop(6).AlignCenter().Image(
                            QrCode.ToImage(content, moduleScale: 3, quietZone: 4, ecc: QrErrorCorrectionLevel.Medium));
                        col.Item().Text(t => t.Span(ctx.GetString(FiscalFields.DocKey)).FontSize(5.5).AlignCenter());
                    }
                }));
            });
        }).Model;
    }

    private static int ItemCount(DocumentContext ctx)
    {
        return ctx.Resolve(FiscalFields.Items) switch
        {
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Array } a => a.GetArrayLength(),
            System.Collections.ICollection c => c.Count,
            _ => 0
        };
    }

    private static void ReceiptLine(ColumnDescriptor col, string label, string value)
    {
        col.Item().Row(r =>
        {
            r.RelativeItem().Text(t => t.Span(label).FontSize(7.5));
            r.ConstantItem(72).Text(t => t.Span(value).FontSize(7.5).AlignRight());
        });
    }
}

internal enum FiscalDocumentKind
{
    Invoice,
    CreditNote,
    DebitNote,
    Exoneration,
    Quote,
    PurchaseOrder,
    ExportInvoice,
    Receipt
}
