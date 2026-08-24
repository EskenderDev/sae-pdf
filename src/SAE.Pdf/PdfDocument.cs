using SAE.Pdf.Core;
using SAE.Pdf.Layout;
using SAE.Pdf.Rendering;

namespace SAE.Pdf;

public sealed class DocumentDescriptor
{
    internal DocumentModel Model { get; } = new();

    public DocumentDescriptor Page(Action<PageDescriptor> configure)
    {
        var descriptor = new PageDescriptor();
        configure(descriptor);
        Model.Pages.Add(descriptor.Template);
        return this;
    }
}

/// <summary>Punto de entrada de la API fluida: <c>PdfDocument.Create(d => d.Page(...))</c>.</summary>
public static class PdfDocument
{
    public static DocumentBuilder Create(Action<DocumentDescriptor> configure)
    {
        var descriptor = new DocumentDescriptor();
        configure(descriptor);
        return new DocumentBuilder(descriptor.Model);
    }

    /// <summary>Compila un template JSON con datos y devuelve el builder listo para generar.</summary>
    public static DocumentBuilder FromTemplate(string json, object? data = null)
    {
        var model = TemplateCompiler.Compile(json, data);
        return new DocumentBuilder(model);
    }

    public static DocumentBuilder FromModel(DocumentModel model) => new(model);
}

public sealed class DocumentBuilder(DocumentModel model)
{
    public DocumentModel Model { get; } = model;

    public PdfGenerationOptions Options { get; private set; } = new();

    public DocumentBuilder WithOptions(PdfGenerationOptions options)
    {
        Options = options ?? new PdfGenerationOptions();
        return this;
    }

    public DocumentBuilder Titled(string title, string? author = null) =>
        WithOptions(new PdfGenerationOptions { Title = title, Author = author });

    public byte[] GenerateBytes()
    {
        if (!model.IsValid)
            throw new InvalidOperationException("El documento no tiene páginas con contenido definido.");

        var renderer = new PdfRenderer { Options = Options };
        new LayoutEngine(model, renderer).Render();
        return renderer.ToByteArray();
    }

    public void Generate(string filePath)
    {
        var bytes = GenerateBytes();
        File.WriteAllBytes(filePath, bytes);
    }

    public void Generate(Stream output)
    {
        using var renderer = new MemoryStreamAdapter(output);
        renderer.Render(model, Options);
    }

    private sealed class MemoryStreamAdapter : IDisposable
    {
        private readonly Stream _output;
        public MemoryStreamAdapter(Stream output) => _output = output;

        public void Render(DocumentModel model, PdfGenerationOptions options)
        {
            var renderer = new PdfRenderer { Options = options };
            new LayoutEngine(model, renderer).Render();
            renderer.WriteTo(_output);
        }

        public void Dispose() { }
    }
}
