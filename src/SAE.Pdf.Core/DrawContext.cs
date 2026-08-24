namespace SAE.Pdf.Core;

/// <summary>Coordenadas en espacio de página PDF (origen abajo-izquierda, unidades pt).</summary>
public interface IRenderSurface
{
    void BeginPage(double width, double height);
    void EndPage();

    void DrawText(string text, TextStyle style, double x, double baselineY,
        double rotationDegrees = 0, double opacity = 1);

    void DrawRectangle(Rect pdfRect, Color? fill, Color? stroke = null, double strokeWidth = 1, double opacity = 1);

    void DrawLine(Point from, Point to, Color color, double strokeWidth, IReadOnlyList<double>? dash = null, double opacity = 1);

    void DrawImage(ImageData image, Rect pdfRect, double opacity = 1);

    void PushClip(Rect pdfRect);
    void PopClip();
}

/// <summary>
/// Contexto de dibujo con origen arriba-izquierda del área útil.
/// Traduce a coordenadas PDF antes de tocar la superficie.
/// </summary>
public sealed class DrawContext
{
    private readonly IRenderSurface _surface;

    public DrawContext(IRenderSurface surface, double pageHeight)
    {
        _surface = surface;
        PageHeight = pageHeight;
        PageNumber = 1;
        TotalPages = 1;
    }

    public double PageHeight { get; private set; }

    public int PageNumber { get; private set; }

    /// <summary>
    /// Se conoce al final de la paginación; los textos se dibujan con el token
    /// literal <c>{{pages}}</c> y la superficie lo resuelve al serializar.
    /// </summary>
    public int TotalPages { get; set; }

    /// <summary>Opacidad actual aplicada a los siguientes dibujos (0..1).</summary>
    public double CurrentOpacity { get; private set; } = 1.0;

    /// <summary>Uso interno del motor de layout al iniciar cada página.</summary>
    public void NotifyNewPage(double height) => PageHeight = height;

    /// <summary>Uso interno del motor de layout al iniciar cada página.</summary>
    public void SetPageNumber(int number) => PageNumber = number;

    public void Text(string text, TextStyle style, double x, double baselineYTopBased, double rotationDegrees = 0) =>
        _surface.DrawText(text, style, x, PageHeight - baselineYTopBased, rotationDegrees, CurrentOpacity);

    public void Rectangle(Rect rect, Color? fill, Color? stroke = null, double strokeWidth = 1) =>
        _surface.DrawRectangle(Flip(rect), fill, stroke, strokeWidth, CurrentOpacity);

    public void Line(Point from, Point to, Color color, double strokeWidth, IReadOnlyList<double>? dash = null) =>
        _surface.DrawLine(
            new Point(from.X, PageHeight - from.Y),
            new Point(to.X, PageHeight - to.Y),
            color, strokeWidth, dash, CurrentOpacity);

    public void Image(ImageData image, Rect destination) =>
        _surface.DrawImage(image, Flip(destination), CurrentOpacity);

    /// <summary>
    /// Aplica una opacidad a todo lo dibujado dentro del bloque devuelto.
    /// Uso: <c>using (context.Opacity(0.15)) { ... }</c>
    /// </summary>
    public IDisposable Opacity(double opacity)
    {
        var previous = CurrentOpacity;
        CurrentOpacity = Math.Clamp(opacity, 0.0, 1.0);
        return new OpacityScope(this, previous);
    }

    public IDisposable Clip(Rect rect)
    {
        _surface.PushClip(Flip(rect));
        return new ClipScope(_surface);
    }

    private Rect Flip(Rect r) => new(r.X, PageHeight - r.Bottom, r.Width, r.Height);

    private sealed class OpacityScope(DrawContext context, double previous) : IDisposable
    {
        public void Dispose() => context.CurrentOpacity = previous;
    }

    private sealed class ClipScope(IRenderSurface surface) : IDisposable
    {
        public void Dispose() => surface.PopClip();
    }
}
