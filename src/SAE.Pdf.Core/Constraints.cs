namespace SAE.Pdf.Core;

public readonly record struct Constraints(double MinWidth, double MaxWidth, double MinHeight, double MaxHeight)
{
    public static readonly Constraints Unlimited = new(0, double.PositiveInfinity, 0, double.PositiveInfinity);

    public static Constraints Width(double maxWidth) => new(0, maxWidth, 0, double.PositiveInfinity);

    public static Constraints Exact(double width, double height) => new(width, width, height, height);

    public Constraints WithMaxWidth(double maxWidth) =>
        new(MinWidth, double.IsInfinity(MaxWidth) ? maxWidth : Math.Min(MaxWidth, maxWidth), MinHeight, MaxHeight);

    public Constraints WithMaxHeight(double maxHeight) =>
        new(MinWidth, MaxWidth, MinHeight, double.IsInfinity(MaxHeight) ? maxHeight : Math.Min(MaxHeight, maxHeight));
}
