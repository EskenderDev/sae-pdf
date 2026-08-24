namespace SAE.Pdf.Core;

public readonly record struct Point(double X, double Y)
{
    public static Point operator +(Point p, Size s) => new(p.X + s.Width, p.Y + s.Height);
}

public readonly record struct Size(double Width, double Height)
{
    public static readonly Size Zero = new(0, 0);
    public bool IsEmpty => Width <= 0 && Height <= 0;
    public Size Constrain(Constraints c) =>
        new(Math.Clamp(Width, c.MinWidth, c.MaxWidth), Math.Clamp(Height, c.MinHeight, c.MaxHeight));
}

public readonly record struct Rect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public static readonly Rect Zero = new(0, 0, 0, 0);

    public Rect Offset(double dx, double dy) => new(X + dx, Y + dy, Width, Height);

    public Rect Shrink(Thickness t) => new(
        X + t.Left,
        Y + t.Top,
        Math.Max(0, Width - t.LeftRight),
        Math.Max(0, Height - t.TopBottom));

    public override string ToString() => $"Rect({X:0.##}, {Y:0.##}, {Width:0.##}x{Height:0.##})";
}

public readonly record struct Thickness(double Left, double Top, double Right, double Bottom)
{
    public double LeftRight => Left + Right;
    public double TopBottom => Top + Bottom;

    public static Thickness Uniform(double value) => new(value, value, value, value);
    public static Thickness Vertical(double value) => new(0, value, 0, value);
    public static Thickness Horizontal(double value) => new(value, 0, value, 0);
}
