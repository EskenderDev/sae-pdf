namespace SAE.Pdf.Core;

public enum ImageFormat
{
    Jpeg,
    Png,
    RawGray
}

public sealed record ImageData(byte[] Bytes, ImageFormat Format, int PixelWidth, int PixelHeight);
