namespace SAE.Pdf.Core;

public enum ImageFitMode
{
    FitWidth,
    FitHeight,
    Stretch
}

/// <summary>
/// Lee dimensiones reales del archivo (JPEG SOF / PNG IHDR) sin decodificar píxeles.
/// </summary>
public static class ImageSniffer
{
    public static ImageData Load(byte[] bytes)
    {
        if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8)
            return LoadJpeg(bytes);

        if (bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == (byte)'P')
            return LoadPng(bytes);

        throw new NotSupportedException("Formato de imagen no soportado. Use JPEG o PNG.");
    }

    public static ImageData Load(string filePath)
    {
        var bytes = File.ReadAllBytes(filePath);
        return bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == (byte)'P'
            ? LoadPng(bytes)
            : LoadJpeg(bytes);
    }

    private static ImageData LoadJpeg(byte[] bytes)
    {
        int i = 2;
        while (i + 9 < bytes.Length)
        {
            if (bytes[i] != 0xFF) { i++; continue; }
            byte marker = bytes[i + 1];

            if (marker is >= 0xC0 and <= 0xCF && marker is not 0xC4 and not 0xC8 and not 0xCC)
            {
                int height = (bytes[i + 5] << 8) | bytes[i + 6];
                int width = (bytes[i + 7] << 8) | bytes[i + 8];
                return new ImageData(bytes, ImageFormat.Jpeg, width, height);
            }

            int length = (bytes[i + 2] << 8) | bytes[i + 3];
            i += 2 + length;
        }

        throw new InvalidDataException("JPEG inválido: no se encontró el marcador SOF.");
    }

    private static ImageData LoadPng(byte[] bytes)
    {
        // IHDR: bytes 16..19 ancho, 20..23 alto
        if (bytes.Length < 24)
            throw new InvalidDataException("PNG inválido.");
        int width = ReadInt32(bytes, 16);
        int height = ReadInt32(bytes, 20);
        return new ImageData(bytes, ImageFormat.Png, width, height);
    }

    private static int ReadInt32(byte[] b, int offset) =>
        (b[offset] << 24) | (b[offset + 1] << 16) | (b[offset + 2] << 8) | b[offset + 3];
}

public sealed class ImageElement(ImageData image, ImageFitMode fitMode = ImageFitMode.FitWidth) : Element
{
    public ImageData Source { get; } = image;
    public ImageFitMode FitMode { get; } = fitMode;

    public override void Draw(DrawContext context, Rect bounds)
    {
        var rect = ComputeRect(bounds);
        context.Image(Source, rect);
    }

    private Rect ComputeRect(Rect bounds)
    {
        double natW = Source.PixelWidth;
        double natH = Source.PixelHeight;
        if (natW <= 0 || natH <= 0) return bounds;

        return FitMode switch
        {
            ImageFitMode.Stretch => bounds,
            ImageFitMode.FitHeight => Centered(bounds, bounds.Height * natW / natH, bounds.Height),
            _ => FitWidthCentered(bounds, natW, natH)
        };
    }

    private static Rect FitWidthCentered(Rect bounds, double natW, double natH)
    {
        double scale = Math.Min(bounds.Width / natW, bounds.Height > 0 ? double.MaxValue : 1);
        double w = natW * scale;
        double h = natH * scale;
        return new Rect(bounds.X + (bounds.Width - w) / 2, bounds.Y, w, h);
    }

    private static Rect Centered(Rect bounds, double w, double h) =>
        new(bounds.X + Math.Max(0, (bounds.Width - w) / 2), bounds.Y, w, h);

    protected override Size MeasureCore(Constraints constraints)
    {
        double maxW = constraints.MaxWidth;
        double natRatio = Source.PixelHeight / (double)Math.Max(1, Source.PixelWidth);

        return FitMode switch
        {
            ImageFitMode.Stretch => new Size(double.IsInfinity(maxW) ? Source.PixelWidth : maxW,
                constraints.MaxHeight),
            ImageFitMode.FitHeight => new Size(constraints.MaxHeight / natRatio, constraints.MaxHeight),
            _ => ComputeFitWidth(maxW, natRatio)
        };
    }

    private static Size ComputeFitWidth(double maxWidth, double ratio)
    {
        if (double.IsInfinity(maxWidth))
            return new Size(0, 0);
        return new Size(maxWidth, maxWidth * ratio);
    }
}
