using SAE.Pdf.Core;
using SAE.Pdf.Layout;
using SAE.Pdf.Rendering;

namespace SAE.Pdf;

/// <summary>Generación directa desde un DocumentModel (útil para pipelines propios).</summary>
public static class PdfGenerator
{
    public static byte[] ToPdfBytes(this DocumentModel model, PdfGenerationOptions? options = null)
    {
        if (!model.IsValid)
            throw new InvalidOperationException("El documento no tiene páginas con contenido definido.");

        options ??= new PdfGenerationOptions();
        options.Title ??= model.Title;
        options.Author ??= model.Author;

        var renderer = new PdfRenderer { Options = options };
        new LayoutEngine(model, renderer).Render();
        return renderer.ToByteArray();
    }

    public static void SaveAs(this DocumentModel model, string filePath, PdfGenerationOptions? options = null) =>
        File.WriteAllBytes(filePath, model.ToPdfBytes(options));

    public static void Generate(this DocumentModel model, string filePath, PdfGenerationOptions? options = null) =>
        model.SaveAs(filePath, options);

    /// <summary>Establece el título (metadatos) del documento y lo devuelve para encadenar.</summary>
    public static DocumentModel Titled(this DocumentModel model, string title)
    {
        model.Title = title;
        return model;
    }
}
