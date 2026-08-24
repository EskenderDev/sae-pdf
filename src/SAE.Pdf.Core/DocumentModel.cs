namespace SAE.Pdf.Core;

public sealed class PageTemplate
{
    public PageSettings Settings { get; set; } = new();
    public Element? Header { get; set; }
    public Element? Content { get; set; }
    public Element? Footer { get; set; }

    /// <summary>Marca de agua dibujada sobre toda la página (opcional).</summary>
    public Element? Watermark { get; set; }
}

public sealed class DocumentModel
{
    public List<PageTemplate> Pages { get; } = new();

    public string? Title { get; set; }
    public string? Author { get; set; }

    public bool IsValid =>
        Pages.Count > 0 && Pages.All(p => p.Content is not null);
}
