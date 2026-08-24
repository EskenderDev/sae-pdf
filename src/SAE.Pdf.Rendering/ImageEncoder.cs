using System.IO.Compression;
using SAE.Pdf.Core;

namespace SAE.Pdf.Rendering;

public sealed class PdfImagePayload
{
    public required byte[] Data { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required bool IsJpeg { get; init; }
    public required string ColorSpace { get; init; }

    /// <summary>Para JPEG se incrusta tal cual (DCTDecode); para PNG se recomprime.</summary>
    public string Filter => IsJpeg ? "/DCTDecode" : "/FlateDecode";
}

public static class ImageEncoder
{
    public static PdfImagePayload Encode(ImageData image)
    {
        return image.Format switch
        {
            ImageFormat.Jpeg => EncodeJpeg(image),
            ImageFormat.Png => EncodePng(image.Bytes),
            ImageFormat.RawGray => EncodeRawGray(image),
            _ => throw new NotSupportedException($"Formato no soportado: {image.Format}")
        };
    }

    /// <summary>Escala de grises 8 bits sin comprimir (1 byte por píxel, fila a fila).</summary>
    private static PdfImagePayload EncodeRawGray(ImageData image)
    {
        using var compressed = new MemoryStream();
        var zlib = new ZLibStream(compressed, CompressionLevel.Optimal);
        zlib.Write(image.Bytes);
        zlib.Dispose();

        return new PdfImagePayload
        {
            Data = compressed.ToArray(),
            Width = image.PixelWidth,
            Height = image.PixelHeight,
            IsJpeg = false,
            ColorSpace = "/DeviceGray"
        };
    }

    private static PdfImagePayload EncodeJpeg(ImageData image)
    {
        var (components, width, height) = JpegInfo.Read(image.Bytes);
        return new PdfImagePayload
        {
            Data = image.Bytes,
            Width = width,
            Height = height,
            IsJpeg = true,
            ColorSpace = components == 1 ? "/DeviceGray" : "/DeviceRGB"
        };
    }

    private static PdfImagePayload EncodePng(byte[] png)
    {
        var decoded = PngDecoder.Decode(png);
        using var compressed = new MemoryStream();
        var zlib = new ZLibStream(compressed, CompressionLevel.Optimal);
        zlib.Write(decoded.PixelData);
        zlib.Dispose();

        return new PdfImagePayload
        {
            Data = compressed.ToArray(),
            Width = decoded.Width,
            Height = decoded.Height,
            IsJpeg = false,
            ColorSpace = "/DeviceRGB"
        };
    }
}

internal static class JpegInfo
{
    public static (int Components, int Width, int Height) Read(byte[] jpeg)
    {
        int i = 2;
        while (i + 9 < jpeg.Length)
        {
            if (jpeg[i] != 0xFF) { i++; continue; }
            byte marker = jpeg[i + 1];

            if (marker is >= 0xC0 and <= 0xCF && marker is not 0xC4 and not 0xC8 and not 0xCC)
            {
                int height = (jpeg[i + 5] << 8) | jpeg[i + 6];
                int width = (jpeg[i + 7] << 8) | jpeg[i + 8];
                int components = jpeg[i + 9];
                return (components, width, height);
            }

            int length = (jpeg[i + 2] << 8) | jpeg[i + 3];
            i += 2 + length;
        }
        throw new InvalidDataException("JPEG inválido: sin marcador SOF.");
    }
}

internal sealed record DecodedPng(int Width, int Height, byte[] PixelData);

/// <summary>Decodificador PNG mínimo: bit depth 8, sin entrelazado. Salida RGB con alpha compuesta en blanco.</summary>
internal static class PngDecoder
{
    private const int Gray = 0, Rgb = 2, Palette = 3, GrayAlpha = 4, Rgba = 6;

    public static DecodedPng Decode(byte[] png)
    {
        ReadOnlySpan<byte> signature = stackalloc byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        if (!png.AsSpan(0, 8).SequenceEqual(signature))
            throw new InvalidDataException("PNG inválido: firma incorrecta.");

        int width = 0, height = 0, bitDepth = 0, colorType = 0, interlace = 0;
        byte[]? palette = null;
        List<(int Offset, int Length)> idatChunks = [];

        int pos = 8;
        while (pos + 8 <= png.Length)
        {
            int length = ReadInt32(png, pos);
            string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            int dataStart = pos + 8;

            switch (type)
            {
                case "IHDR":
                    width = ReadInt32(png, dataStart);
                    height = ReadInt32(png, dataStart + 4);
                    bitDepth = png[dataStart + 8];
                    colorType = png[dataStart + 9];
                    interlace = png[dataStart + 12];
                    break;
                case "PLTE":
                    palette = png[dataStart..(dataStart + length)];
                    break;
                case "IDAT":
                    idatChunks.Add((dataStart, length));
                    break;
                case "IEND":
                    goto done;
            }

            pos = dataStart + length + 4;
        }
done:
        Validate(width, height, bitDepth, colorType, interlace);

        using var rawStream = new MemoryStream();
        foreach (var (offset, length) in idatChunks)
            rawStream.Write(png, offset, length);
        rawStream.Position = 0;

        var inflated = new MemoryStream();
        using (var zlib = new ZLibStream(rawStream, CompressionMode.Decompress))
            zlib.CopyTo(inflated);

        var raw = inflated.ToArray();
        int channels = colorType switch { Gray => 1, Rgb => 3, Palette => 1, GrayAlpha => 2, _ => 4 };
        int stride = width * channels;

        var pixels = Unfilter(raw, width, height, stride);
        var rgb = ToRgb(pixels, width, height, channels, colorType, palette);

        return new DecodedPng(width, height, rgb);
    }

    private static void Validate(int w, int h, int depth, int colorType, int interlace)
    {
        if (w <= 0 || h <= 0) throw new InvalidDataException("PNG sin dimensiones válidas.");
        if (depth != 8) throw new NotSupportedException($"PNG con bit depth {depth} no soportado (solo 8).");
        if (interlace != 0) throw new NotSupportedException("PNG entrelazado (Adam7) no soportado.");
        if (colorType is not (Gray or Rgb or GrayAlpha or Rgba))
            throw new NotSupportedException($"ColorType PNG {colorType} no soportado (use RGB, RGBA o gris de 8 bits).");
        if (colorType == Palette) throw new NotSupportedException("PNG paleta no soportado aún.");
    }

    private static byte[] Unfilter(byte[] raw, int width, int height, int stride)
    {
        var output = new byte[height * stride];
        int inPos = 0;

        for (int y = 0; y < height; y++)
        {
            byte filter = raw[inPos++];
            int rowStart = y * stride;

            for (int x = 0; x < stride; x++)
            {
                byte value = raw[inPos + x];
                byte left = x >= 1 ? output[rowStart + x - 1] : (byte)0;
                byte up = y > 0 ? output[rowStart - stride + x] : (byte)0;
                byte upLeft = y > 0 && x >= 1 ? output[rowStart - stride + x - 1] : (byte)0;

                output[rowStart + x] = filter switch
                {
                    0 => value,
                    1 => (byte)(value + left),
                    2 => (byte)(value + up),
                    3 => (byte)(value + ((left + up) >> 1)),
                    4 => (byte)(value + Paeth(left, up, upLeft)),
                    _ => throw new InvalidDataException($"Filtro PNG desconocido: {filter}.")
                };
            }
            inPos += stride;
        }

        // si el stream inflado trae menos bytes de los esperados, rellenar
        if (raw.Length - inPos != 0 && inPos > raw.Length)
            throw new InvalidDataException("PNG corrupto: datos insuficientes.");

        return output;
    }

    private static byte[] ToRgb(byte[] pixels, int width, int height, int channels, int colorType, byte[]? palette)
    {
        var rgb = new byte[width * height * 3];

        for (int i = 0; i < width * height; i++)
        {
            int src = i * channels;
            int dst = i * 3;

            switch (colorType)
            {
                case Gray:
                    rgb[dst] = rgb[dst + 1] = rgb[dst + 2] = pixels[src];
                    break;
                case GrayAlpha:
                    rgb[dst] = rgb[dst + 1] = rgb[dst + 2] = Composite(pixels[src], pixels[src + 1]);
                    break;
                case Rgb:
                    rgb[dst] = pixels[src];
                    rgb[dst + 1] = pixels[src + 1];
                    rgb[dst + 2] = pixels[src + 2];
                    break;
                case Rgba:
                    rgb[dst] = Composite(pixels[src], pixels[src + 3]);
                    rgb[dst + 1] = Composite(pixels[src + 1], pixels[src + 3]);
                    rgb[dst + 2] = Composite(pixels[src + 2], pixels[src + 3]);
                    break;
            }
        }
        return rgb;

        static byte Composite(byte value, byte alpha) =>
            (byte)((value * alpha + 255 * (255 - alpha)) / 255);
    }

    private static int Paeth(byte a, byte b, byte c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static int ReadInt32(byte[] b, int offset) =>
        (b[offset] << 24) | (b[offset + 1] << 16) | (b[offset + 2] << 8) | b[offset + 3];
}
