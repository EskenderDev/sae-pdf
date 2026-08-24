namespace SAE.Pdf.Fiscal;

/// <summary>Rutas convencionales de datos para documentos fiscales en SAE.LITE.</summary>
public static class FiscalFields
{
    public const string CompanyName = "company.name";
    public const string CompanyTaxId = "company.taxId";
    public const string CompanyPhone = "company.phone";
    public const string CompanyEmail = "company.email";
    public const string CompanyAddress = "company.address";

    public const string CustomerName = "customer.name";
    public const string CustomerTaxIdType = "customer.taxIdType";
    public const string CustomerTaxId = "customer.taxId";
    public const string CustomerEmail = "customer.email";
    public const string CustomerPhone = "customer.phone";
    public const string CustomerAddress = "customer.address";

    public const string DocConsecutive = "document.consecutive";
    public const string DocKey = "document.key";
    public const string DocDate = "document.date";
    public const string DocCondition = "document.condition";
    public const string DocCreditDays = "document.creditDays";
    public const string DocPaymentMethod = "document.paymentMethod";
    public const string DocSeller = "document.seller";
    public const string DocCurrency = "document.currency";
    public const string DocReference = "document.reference";
    public const string DocNotes = "notes.text";

    public const string Items = "items";

    public const string TotalsSubtotal = "totals.subTotal";
    public const string TotalsDiscount = "totals.discount";
    public const string TotalsTax = "totals.tax";
    public const string TotalsExonerated = "totals.exonerated";
    public const string TotalsGrand = "totals.grandTotal";

    // ---------- exportación ----------
    public const string ExportIncoterm = "export.incoterm";
    public const string ExportDestination = "export.destination";
    public const string ExportDua = "export.dua";
    public const string ExportMode = "export.mode";
    public const string ExportGrossWeight = "export.grossWeight";

    // ---------- exoneración ----------
    public const string ExonerationNumber = "exoneration.number";
    public const string ExonerationInstitution = "exoneration.institution";
    public const string ExonerationPercentage = "exoneration.percentage";
    public const string ExonerationDate = "exoneration.date";

    // ---------- cotización / orden de compra ----------
    public const string QuoteValidDays = "quote.validDays";
    public const string QuoteValidUntil = "quote.validUntil";
    public const string OrderDelivery = "order.delivery";
    public const string OrderTerms = "order.terms";
}

public sealed class FiscalTemplateOptions
{
    /// <summary>Símbolo o código de moneda mostrado junto a los montos.</summary>
    public string CurrencySymbol { get; set; } = "CRC ";

    public bool ShowLogo { get; set; }
    public string? LogoPath { get; set; }

    public bool ShowCabys { get; set; }
    public bool ShowUnitColumn { get; set; } = true;
    public bool ShowSeller { get; set; }
    public bool ShowPaymentMethod { get; set; } = true;

    /// <summary>Dibuja el código QR del documento electrónico (fiscal).</summary>
    public bool ShowQr { get; set; } = true;

    /// <summary>Contenido a codificar en el QR; por defecto usa la clave (document.key).</summary>
    public string? QrContent { get; set; }

    /// <summary>Tamaño del QR en puntos (cuadrado).</summary>
    public int QrSize { get; set; } = 72;

    /// <summary>Leyenda legal al pie (resolución DGT).</summary>
    public string? LegalCaption { get; set; }

    /// <summary>Marca de agua de texto (p.ej. "BORRADOR", "COPIA", "ANULADO").</summary>
    public string? WatermarkText { get; set; }

    /// <summary>Marca de agua con imagen/logotipo centrado.</summary>
    public string? WatermarkImagePath { get; set; }

    /// <summary>Opacidad de la marca de agua (0..1).</summary>
    public double WatermarkOpacity { get; set; } = 0.30;

    /// <summary>Ángulo de rotación del texto (grados).</summary>
    public double WatermarkRotation { get; set; } = 45;

    /// <summary>Color del texto de la marca de agua.</summary>
    public string WatermarkColor { get; set; } = "#B23A3A";

    /// <summary>Tamaño de fuente del texto de la marca de agua.</summary>
    public double WatermarkFontSize { get; set; } = 48;
}
