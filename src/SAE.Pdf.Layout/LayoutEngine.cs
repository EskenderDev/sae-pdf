using SAE.Pdf.Core;

namespace SAE.Pdf.Layout;

/// <summary>
/// Motor de layout: recorre las plantillas de página, dibuja header y footer en cada
/// página generada y pagina el contenido cuando desborda partiendo elementos
/// (texto por líneas, tablas por filas, columnas por items).
/// </summary>
public sealed class LayoutEngine(DocumentModel document, IRenderSurface surface)
{
    private const double Epsilon = 0.01;
    private const double MinBodyHeight = 40;
    private const double MaxHeaderFooterRatio = 0.4;

    private readonly DrawContext _context = new(surface, 800);
    private int _pageNumber;
    private double _cursorY;

    public void Render()
    {
        foreach (var template in document.Pages)
            RenderTemplate(template);

        if (document.Pages.Count > 0)
            FinishPage(document.Pages[^1]);
        else
            surface.EndPage();
    }

    private void RenderTemplate(PageTemplate template)
    {
        var settings = template.Settings;
        var oriented = settings.Size.Oriented(settings.Orientation);
        double pageWidth = oriented.Width;
        double pageHeight = oriented.Height;

        var contentArea = new Rect(
            settings.Margin.Left,
            settings.Margin.Top,
            Math.Max(0, pageWidth - settings.Margin.LeftRight),
            Math.Max(0, pageHeight - settings.Margin.TopBottom));

        double headerHeight = 0, footerHeight = 0;

        if (template.Header is not null)
            headerHeight = Math.Min(
                template.Header.Measure(Constraints.Width(contentArea.Width)).Height,
                contentArea.Height * MaxHeaderFooterRatio);

        if (template.Footer is not null)
            footerHeight = Math.Min(
                template.Footer.Measure(Constraints.Width(contentArea.Width)).Height,
                contentArea.Height * MaxHeaderFooterRatio);

        var bodyArea = new Rect(
            contentArea.X,
            contentArea.Y + headerHeight,
            contentArea.Width,
            Math.Max(MinBodyHeight, contentArea.Height - headerHeight - footerHeight));

        StartNewPage(pageWidth, pageHeight, template, contentArea, headerHeight, footerHeight);

        var pending = new Queue<Element>();
        if (template.Content is not null)
            pending.Enqueue(template.Content);

        bool freshPage = true;

        while (pending.Count > 0)
        {
            var element = pending.Dequeue();

            if (element is PageBreakElement)
            {
                if (!freshPage)
                {
                    StartNewPage(pageWidth, pageHeight, template, contentArea, headerHeight, footerHeight);
                    freshPage = true;
                }
                continue;
            }

            double availableHeight = Math.Max(0, bodyArea.Bottom - _cursorY);
            var size = element.Measure(Constraints.Width(bodyArea.Width));

            bool fits = size.Height <= availableHeight + Epsilon;
            bool hasBreak = element.HasPendingPageBreak;

            // Cabe completo y sin saltos internos: dibujar tal cual.
            if (fits && !hasBreak)
            {
                element.Draw(_context, new Rect(bodyArea.X, _cursorY, bodyArea.Width, size.Height));
                _cursorY += size.Height;
                freshPage = false;
                continue;
            }

            // Desborda o contiene saltos explícitos: intentar partirlo aunque
            // la página esté vacía (un documento más alto que una página SIEMPRE
            // debe paginar, y un salto explícito delimita páginas).
            if (element.TrySplit(availableHeight) is { } attempt &&
                attempt.Head is not null && attempt.Tail is not null &&
                attempt.Head.Measure(Constraints.Width(bodyArea.Width)).Height > Epsilon)
            {
                attempt.Head.Draw(_context, new Rect(bodyArea.X, _cursorY, bodyArea.Width, availableHeight));
                StartNewPage(pageWidth, pageHeight, template, contentArea, headerHeight, footerHeight);
                freshPage = true;
                pending.Enqueue(attempt.Tail);
                continue;
            }

            // Tenía saltos pero ya no se puede partir más: dibujarlo completo.
            if (fits)
            {
                element.Draw(_context, new Rect(bodyArea.X, _cursorY, bodyArea.Width, size.Height));
                _cursorY += size.Height;
                freshPage = false;
                continue;
            }

            // No se puede partir: si la página ya tiene contenido, moverlo entero a la siguiente.
            if (!freshPage)
            {
                StartNewPage(pageWidth, pageHeight, template, contentArea, headerHeight, footerHeight);
                freshPage = true;
                pending.Enqueue(element);
                continue;
            }

            // Último recurso en página vacía: dibujar recortado.
            DrawClipped(element, bodyArea);
            freshPage = false;
        }
    }

    private void DrawClipped(Element element, Rect bodyArea)
    {
        double availableHeight = Math.Max(1, bodyArea.Bottom - _cursorY);
        using var clip = _context.Clip(new Rect(bodyArea.X, _cursorY, bodyArea.Width, availableHeight));
        element.Draw(_context, new Rect(bodyArea.X, _cursorY, bodyArea.Width,
            element.Measure(Constraints.Width(bodyArea.Width)).Height));
    }

    private void StartNewPage(double width, double height, PageTemplate template,
        Rect contentArea, double headerHeight, double footerHeight)
    {
        if (_pageNumber > 0)
            FinishPage(template);

        surface.BeginPage(width, height);
        _pageNumber++;
        _context.NotifyNewPage(height);
        _context.SetPageNumber(_pageNumber);

        if (template.Header is not null && headerHeight > 0)
        {
            var rect = new Rect(contentArea.X, contentArea.Y, contentArea.Width, headerHeight);
            using var clip = _context.Clip(rect);
            template.Header.Draw(_context, rect);
        }

        if (template.Footer is not null && footerHeight > 0)
        {
            double top = height - template.Settings.Margin.Bottom - footerHeight;
            var rect = new Rect(contentArea.X, top, contentArea.Width, footerHeight);
            using var clip = _context.Clip(rect);
            template.Footer.Draw(_context, rect);
        }

        _cursorY = contentArea.Y + headerHeight;
    }

    /// <summary>Dibuja la marca de agua (si existe) sobre la página y la cierra.</summary>
    private void FinishPage(PageTemplate template)
    {
        if (template.Watermark is not null)
        {
            var oriented = template.Settings.Size.Oriented(template.Settings.Orientation);
            template.Watermark.Draw(_context, new Rect(0, 0, oriented.Width, oriented.Height));
        }
        surface.EndPage();
    }
}
