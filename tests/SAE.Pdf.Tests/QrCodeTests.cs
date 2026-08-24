using SAE.Pdf.Core;

namespace SAE.Pdf.Tests;

public class QrCodeTests
{
    private static int Size(int version) => version * 4 + 17;

    [Theory]
    [InlineData("H", QrErrorCorrectionLevel.Low, 1)]
    [InlineData("Hello, SAE.Pdf", QrErrorCorrectionLevel.Medium, 1)]
    [InlineData("https://tribunet.hacienda.go.cr/docs/00100001010000020261", QrErrorCorrectionLevel.Medium, 4)]
    [InlineData("Clave 5060108240031012345678900123456789012345678", QrErrorCorrectionLevel.Quartile, 5)]
    public void Genera_Matriz_ConTamañoCorrecto(string text, QrErrorCorrectionLevel ecc, int expectedVersion)
    {
        var m = QrCode.Generate(text, ecc);
        Assert.Equal(Size(expectedVersion), m.GetLength(0));
        Assert.Equal(Size(expectedVersion), m.GetLength(1));
    }

    [Fact]
    public void Patrones_Finder_PresentesEnLasTresEsquinas()
    {
        var m = QrCode.Generate("SAE.Pdf", QrErrorCorrectionLevel.Medium);
        int s = m.GetLength(0);

        AssertFinder(m, 3, 3);
        AssertFinder(m, s - 4, 3);
        AssertFinder(m, 3, s - 4);
    }

    private static void AssertFinder(bool[,] m, int cx, int cy)
    {
        // centro y anillo exterior oscuros
        for (int d = 0; d <= 3; d++)
        {
            bool dark = d != 2; // distancia 2 es el anillo claro
            Assert.Equal(dark, m[cy, cx + d]);
            Assert.Equal(dark, m[cy, cx - d]);
            Assert.Equal(dark, m[cy + d, cx]);
            Assert.Equal(dark, m[cy - d, cx]);
        }
    }

    [Fact]
    public void Timing_Pattern_AlternaOscuroYClaro()
    {
        var m = QrCode.Generate("timing", QrErrorCorrectionLevel.Low);
        for (int i = 8; i < m.GetLength(0) - 8; i++)
        {
            Assert.Equal(i % 2 == 0, m[6, i]);
            Assert.Equal(i % 2 == 0, m[i, 6]);
        }
    }

    [Fact]
    public void Generacion_EsDeterminista()
    {
        var a = QrCode.Generate("mismo contenido", QrErrorCorrectionLevel.Medium);
        var b = QrCode.Generate("mismo contenido", QrErrorCorrectionLevel.Medium);
        Assert.Equal(a, b);
    }

    [Fact]
    public void ToImage_ProduceEscalaDeGrisesConZonaDeSilencio()
    {
        var img = QrCode.ToImage("imagen", moduleScale: 3, quietZone: 4, ecc: QrErrorCorrectionLevel.Low);
        Assert.Equal(ImageFormat.RawGray, img.Format);
        Assert.Equal(3, img.PixelWidth / (Size(1) + 8)); // versión 1 + 8 módulos de silencio

        int dark = img.Bytes.Count(b => b == 0);
        int light = img.Bytes.Count(b => b == 255);
        Assert.True(dark > 0, "debe haber módulos oscuros");
        Assert.True(light > 0, "debe haber módulos claros");

        // la zona de silencio (borde) debe ser completamente clara
        int dim = img.PixelWidth;
        for (int x = 0; x < dim; x++)
        {
            Assert.Equal(255, img.Bytes[x]);              // fila superior
            Assert.Equal(255, img.Bytes[(dim - 1) * dim + x]); // fila inferior
        }
    }
}
