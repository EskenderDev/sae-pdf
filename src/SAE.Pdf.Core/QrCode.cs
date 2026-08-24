using System.Text;

namespace SAE.Pdf.Core;

public enum QrErrorCorrectionLevel
{
    Low = 0,
    Medium = 1,
    Quartile = 2,
    High = 3
}

/// <summary>
/// Codificador QR autónomo (sin dependencias), conforme a ISO/IEC 18004:
/// modo Byte, selección automática de versión (1-40), corrección Reed-Solomon,
/// patrones de máscara y penalización. Produce una matriz booleana (true = módulo oscuro)
/// o una imagen en escala de grises lista para incrustar en el PDF.
/// </summary>
public static class QrCode
{
    public static bool[,] Generate(string text, QrErrorCorrectionLevel ecc = QrErrorCorrectionLevel.Medium)
    {
        if (string.IsNullOrEmpty(text))
            throw new ArgumentException("El contenido del QR no puede estar vacío.", nameof(text));

        var encoder = new QrEncoder(ecc);
        return encoder.Build(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>
    /// Genera una imagen monocroma (blanco de fondo, módulos negros) lista para
    /// dibujarse en el documento, con zona de silencio y factor de escala.
    /// </summary>
    public static ImageData ToImage(string text, int moduleScale = 4, int quietZone = 4,
        QrErrorCorrectionLevel ecc = QrErrorCorrectionLevel.Medium)
    {
        var matrix = Generate(text, ecc);
        int size = matrix.GetLength(0);
        int dim = size + quietZone * 2;
        int pixels = dim * moduleScale;

        var gray = new byte[pixels * pixels];
        Array.Fill(gray, (byte)255);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (!matrix[y, x]) continue;
                int baseX = (x + quietZone) * moduleScale;
                int baseY = (y + quietZone) * moduleScale;
                for (int dy = 0; dy < moduleScale; dy++)
                {
                    int row = (baseY + dy) * pixels + baseX;
                    for (int dx = 0; dx < moduleScale; dx++)
                        gray[row + dx] = 0;
                }
            }
        }

        return new ImageData(gray, ImageFormat.RawGray, pixels, pixels);
    }
}

internal sealed class QrEncoder
{
    private const int PenN1 = 3, PenN2 = 3, PenN3 = 40, PenN4 = 10;

    private readonly QrErrorCorrectionLevel _ecc;
    private int _version = -1;
    private int _size = -1;
    private bool[,] _modules = new bool[0, 0];
    private bool[,] _isFunction = new bool[0, 0];

    public QrEncoder(QrErrorCorrectionLevel ecc) => _ecc = ecc;

    public bool[,] Build(byte[] data)
    {
        _version = ChooseVersion(data);
        _size = _version * 4 + 17;
        _modules = new bool[_size, _size];
        _isFunction = new bool[_size, _size];

        var codewords = EncodeData(data);
        codewords = AddEccAndInterleave(codewords);

        DrawFunctionPatterns();
        DrawCodewords(codewords);

        ApplyBestMask();
        return _modules;
    }

    // ---------- selección de versión ----------

    private int ChooseVersion(byte[] data)
    {
        for (int v = 1; v <= 40; v++)
        {
            int dataCodewords = NumDataCodewords(v);
            int dataBits = dataCodewords * 8;
            int countBits = v <= 9 ? 8 : 16;
            int usableBits = dataBits - 4 - countBits;
            if (data.Length * 8 <= usableBits)
                return v;
        }
        throw new ArgumentException("El contenido es demasiado largo para un código QR (versión 40).");
    }

    private int NumDataCodewords(int version)
    {
        int rawCodewords = RawDataModules[version] / 8;
        int numBlocks = NumEccBlocks[_eccIndex, version];
        int eccPerBlock = EccCodewordsPerBlock[_eccIndex, version];
        return rawCodewords - numBlocks * eccPerBlock;
    }

    private int _eccIndex => (int)_ecc;

    // ---------- codificación de datos ----------

    private byte[] EncodeData(byte[] data)
    {
        var bits = new List<bool>();
        int countBits = _version <= 9 ? 8 : 16;
        int dataCodewords = NumDataCodewords(_version);
        int capacityBits = dataCodewords * 8;

        Append(bits, 0b0100, 4);                 // modo Byte
        Append(bits, data.Length, countBits);    // indicador de longitud
        foreach (var b in data)
            Append(bits, b, 8);

        // terminador y relleno hasta completar la capacidad
        Append(bits, 0, Math.Min(4, capacityBits - bits.Count));
        while (bits.Count % 8 != 0)
            bits.Add(false);
        byte[] pad = { 0xEC, 0x11 };
        for (int i = 0; bits.Count < capacityBits; i++)
            Append(bits, pad[i & 1], 8);

        var result = new byte[bits.Count / 8];
        for (int i = 0; i < result.Length; i++)
        {
            int b = 0;
            for (int j = 0; j < 8; j++)
                b = (b << 1) | (bits[i * 8 + j] ? 1 : 0);
            result[i] = (byte)b;
        }
        return result;
    }

    private static void Append(List<bool> bits, int value, int length)
    {
        for (int i = length - 1; i >= 0; i--)
            bits.Add(((value >> i) & 1) != 0);
    }

    // ---------- Reed-Solomon ----------

    private static readonly int[] Exp = BuildExp();
    private static readonly int[] Log = BuildLog();

    private static int[] BuildExp()
    {
        var exp = new int[256];
        int x = 1;
        for (int i = 0; i < 255; i++)
        {
            exp[i] = x;
            x <<= 1;
            if ((x & 0x100) != 0) x ^= 0x11D;
        }
        exp[255] = exp[0];
        return exp;
    }

    private static int[] BuildLog()
    {
        var log = new int[256];
        for (int i = 0; i < 255; i++)
            log[Exp[i]] = i;
        return log;
    }

    private static int Multiply(int a, int b) =>
        a == 0 || b == 0 ? 0 : Exp[(Log[a] + Log[b]) % 255];

    /// <summary>
    /// Polinomio generador de Reed-Solomon de grado <paramref name="degree"/>, con coeficientes
    /// de mayor a menor grado (excluyendo el término líder 1). Longitud = degree.
    /// </summary>
    private static byte[] ReedSolomonDivisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1; // término constante de x^0
        int root = 1;           // α^0
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < result.Length; j++)
            {
                result[j] = (byte)Multiply(result[j], root);
                if (j + 1 < result.Length)
                    result[j] ^= result[j + 1];
            }
            root = Multiply(root, 2);
        }
        return result;
    }

    private static byte[] ReedSolomonRemainder(byte[] data, byte[] divisor)
    {
        var result = new byte[divisor.Length];
        foreach (var b in data)
        {
            byte factor = (byte)(b ^ result[0]);
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (int i = 0; i < result.Length; i++)
                result[i] ^= (byte)Multiply(divisor[i], factor);
        }
        return result;
    }

    private byte[] AddEccAndInterleave(byte[] data)
    {
        int numBlocks = NumEccBlocks[_eccIndex, _version];
        int eccPerBlock = EccCodewordsPerBlock[_eccIndex, _version];
        int rawCodewords = RawDataModules[_version] / 8;
        int totalData = rawCodewords - numBlocks * eccPerBlock;

        int shortDataLen = totalData / numBlocks;
        int numLongBlocks = totalData % numBlocks;

        var blocks = new byte[numBlocks][];
        var divisor = ReedSolomonDivisor(eccPerBlock);

        int k = 0;
        for (int b = 0; b < numBlocks; b++)
        {
            int dataLen = shortDataLen + (b >= numBlocks - numLongBlocks ? 1 : 0);
            var dat = new byte[dataLen];
            Array.Copy(data, k, dat, 0, dataLen);
            k += dataLen;

            var ecc = ReedSolomonRemainder(dat, divisor);
            var block = new byte[dat.Length + ecc.Length];
            Array.Copy(dat, block, dat.Length);
            Array.Copy(ecc, 0, block, dat.Length, ecc.Length);
            blocks[b] = block;
        }

        var result = new byte[totalData + numBlocks * eccPerBlock];
        int pos = 0;
        for (int i = 0; i < shortDataLen + 1; i++)
        {
            for (int b = 0; b < numBlocks; b++)
            {
                if (i < blocks[b].Length - eccPerBlock)
                    result[pos++] = blocks[b][i];
            }
        }
        for (int i = 0; i < eccPerBlock; i++)
        {
            for (int b = 0; b < numBlocks; b++)
                result[pos++] = blocks[b][blocks[b].Length - eccPerBlock + i];
        }
        return result;
    }

    // ---------- patrones de función ----------

    private void DrawFunctionPatterns()
    {
        for (int i = 0; i < _size; i++)
        {
            SetFunction(6, i, i % 2 == 0);
            SetFunction(i, 6, i % 2 == 0);
        }

        DrawFinderPattern(3, 3);
        DrawFinderPattern(_size - 4, 3);
        DrawFinderPattern(3, _size - 4);

        int[] align = AlignmentPatternPositions[_version];
        for (int i = 0; i < align.Length; i++)
        {
            for (int j = 0; j < align.Length; j++)
            {
                if ((i == 0 && j == 0) || (i == 0 && j == align.Length - 1) || (i == align.Length - 1 && j == 0))
                    continue;
                DrawAlignmentPattern(align[i], align[j]);
            }
        }

        DrawFormatBits(0);
        DrawVersionInfo();
    }

    private void DrawFinderPattern(int x, int y)
    {
        for (int dy = -4; dy <= 4; dy++)
        {
            for (int dx = -4; dx <= 4; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= _size || yy >= _size) continue;
                int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                SetFunction(xx, yy, dist != 2 && dist != 4);
            }
        }
    }

    private void DrawAlignmentPattern(int x, int y)
    {
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
                SetFunction(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }
    }

    private void DrawFormatBits(int mask)
    {
        int data = (GetFormatEccBits() << 3) | mask;
        int rem = data;
        for (int i = 0; i < 10; i++)
            rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        int bits = (data << 10 | rem) ^ 0x5412;

        for (int i = 0; i <= 5; i++)
            SetFunction(8, i, GetBit(bits, i));
        SetFunction(8, 7, GetBit(bits, 6));
        SetFunction(8, 8, GetBit(bits, 7));
        SetFunction(7, 8, GetBit(bits, 8));
        for (int i = 9; i < 15; i++)
            SetFunction(14 - i, 8, GetBit(bits, i));

        for (int i = 0; i < 8; i++)
            SetFunction(_size - 1 - i, 8, GetBit(bits, i));
        for (int i = 8; i < 15; i++)
            SetFunction(8, _size - 15 + i, GetBit(bits, i));
        SetFunction(8, _size - 8, true);
    }

    private void DrawVersionInfo()
    {
        if (_version < 7) return;

        int rem = _version;
        for (int i = 0; i < 12; i++)
            rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
        int bits = (_version << 12) | rem;

        for (int i = 0; i < 18; i++)
        {
            bool bit = GetBit(bits, i);
            int a = _size - 11 + i % 3;
            int b = i / 3;
            SetFunction(a, b, bit);
            SetFunction(b, a, bit);
        }
    }

    private int GetFormatEccBits() => _ecc switch
    {
        QrErrorCorrectionLevel.Low => 1,
        QrErrorCorrectionLevel.Medium => 0,
        QrErrorCorrectionLevel.Quartile => 3,
        _ => 2
    };

    private void SetFunction(int x, int y, bool dark)
    {
        _modules[y, x] = dark;
        _isFunction[y, x] = true;
    }

    // ---------- colocación de datos ----------

    private void DrawCodewords(byte[] data)
    {
        int i = 0;
        for (int right = _size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < _size; vert++)
            {
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j;
                    bool upward = ((right + 1) & 2) == 0;
                    int y = upward ? _size - 1 - vert : vert;
                    if (!_isFunction[y, x] && i < data.Length * 8)
                    {
                        _modules[y, x] = GetBit(data[i >> 3], 7 - (i & 7));
                        i++;
                    }
                }
            }
        }
        if (i != data.Length * 8)
            throw new InvalidOperationException("Error interno: no se colocaron todos los bits de datos.");
    }

    // ---------- máscaras ----------

    private void ApplyBestMask()
    {
        int bestMask = 0;
        int bestPenalty = int.MaxValue;

        for (int mask = 0; mask < 8; mask++)
        {
            ApplyMask(mask);
            DrawFormatBits(mask);
            int penalty = GetPenaltyScore();
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMask = mask;
            }
            ApplyMask(mask); // deshacer (la máscara es su propia inversa)
        }

        ApplyMask(bestMask);
        DrawFormatBits(bestMask);
    }

    private void ApplyMask(int mask)
    {
        for (int y = 0; y < _size; y++)
        {
            for (int x = 0; x < _size; x++)
            {
                bool invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    7 => ((x + y) % 2 + x * y % 3) % 2 == 0,
                    _ => false
                };
                if (invert && !_isFunction[y, x])
                    _modules[y, x] = !_modules[y, x];
            }
        }
    }

    // ---------- penalización ----------

    private int GetPenaltyScore()
    {
        int result = 0;

        for (int y = 0; y < _size; y++)
        {
            bool runColor = false;
            int runX = 0;
            var history = new int[7];
            for (int x = 0; x < _size; x++)
            {
                if (_modules[y, x] == runColor)
                {
                    runX++;
                    if (runX == 5) result += PenN1;
                    else if (runX > 5) result++;
                }
                else
                {
                    FinderAddHistory(runX, history);
                    if (!runColor) result += FinderCountPatterns(history) * PenN3;
                    runColor = _modules[y, x];
                    runX = 1;
                }
            }
            result += FinderTerminateAndCount(runColor, runX, history) * PenN3;
        }

        for (int x = 0; x < _size; x++)
        {
            bool runColor = false;
            int runY = 0;
            var history = new int[7];
            for (int y = 0; y < _size; y++)
            {
                if (_modules[y, x] == runColor)
                {
                    runY++;
                    if (runY == 5) result += PenN1;
                    else if (runY > 5) result++;
                }
                else
                {
                    FinderAddHistory(runY, history);
                    if (!runColor) result += FinderCountPatterns(history) * PenN3;
                    runColor = _modules[y, x];
                    runY = 1;
                }
            }
            result += FinderTerminateAndCount(runColor, runY, history) * PenN3;
        }

        for (int y = 0; y < _size - 1; y++)
        {
            for (int x = 0; x < _size - 1; x++)
            {
                bool c = _modules[y, x];
                if (c == _modules[y, x + 1] && c == _modules[y + 1, x] && c == _modules[y + 1, x + 1])
                    result += PenN2;
            }
        }

        int dark = 0;
        foreach (var m in _modules) if (m) dark++;
        int total = _size * _size;
        int k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
        result += k * PenN4;

        return result;
    }

    private void FinderAddHistory(int currentRun, int[] history)
    {
        if (history[0] == 0)
            currentRun += _size;
        Array.Copy(history, 0, history, 1, history.Length - 1);
        history[0] = currentRun;
    }

    private static int FinderCountPatterns(int[] history)
    {
        int n = history[1];
        bool core = n > 0 && history[2] == n && history[3] == n * 3 && history[4] == n && history[5] == n;
        return (core && history[0] >= n * 4 && history[6] >= n ? 1 : 0)
             + (core && history[6] >= n * 4 && history[0] >= n ? 1 : 0);
    }

    private int FinderTerminateAndCount(bool runColor, int currentRun, int[] history)
    {
        if (runColor)
        {
            FinderAddHistory(currentRun, history);
            currentRun = 0;
        }
        currentRun += _size;
        FinderAddHistory(currentRun, history);
        return FinderCountPatterns(history);
    }

    private static bool GetBit(int value, int i) => ((value >> i) & 1) != 0;

    // ---------- tablas estándar ----------

    private static readonly int[] RawDataModules =
    {
        -1,
        208, 359, 567, 807, 1079, 1383, 1568, 1936, 2336, 2768, 3232, 3728, 4256, 4651, 5243, 5867, 6523,
        7211, 7931, 8683, 9252, 10068, 10916, 11796, 12668, 13648, 14648, 15371, 16411, 17483, 18587, 19715,
        20867, 22043, 23255, 24491, 25739, 27011, 28307, 29627
    };

    private static readonly int[,] EccCodewordsPerBlock =
    {
        { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
        { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 }
    };

    private static readonly int[,] NumEccBlocks =
    {
        { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
        { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
        { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
        { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 }
    };

    private static readonly int[][] AlignmentPatternPositions =
    {
        [],
        [],
        [6, 18],
        [6, 22],
        [6, 26],
        [6, 30],
        [6, 34],
        [6, 22, 38],
        [6, 24, 42],
        [6, 26, 46],
        [6, 28, 50],
        [6, 30, 54],
        [6, 32, 58],
        [6, 34, 62],
        [6, 26, 46, 66],
        [6, 26, 48, 70],
        [6, 26, 50, 74],
        [6, 30, 54, 78],
        [6, 30, 56, 82],
        [6, 30, 58, 86],
        [6, 34, 62, 90],
        [6, 28, 50, 72, 94],
        [6, 26, 50, 74, 98],
        [6, 30, 54, 78, 102],
        [6, 28, 54, 80, 106],
        [6, 32, 58, 84, 110],
        [6, 30, 58, 86, 114],
        [6, 34, 62, 90, 118],
        [6, 26, 50, 74, 98, 122],
        [6, 30, 54, 78, 102, 126],
        [6, 26, 52, 78, 104, 130],
        [6, 30, 56, 82, 108, 134],
        [6, 34, 60, 86, 112, 138],
        [6, 30, 58, 86, 114, 142],
        [6, 34, 62, 90, 118, 146],
        [6, 30, 54, 78, 102, 126, 150],
        [6, 24, 50, 76, 102, 128, 154],
        [6, 28, 54, 80, 106, 132, 158],
        [6, 32, 58, 84, 110, 136, 162],
        [6, 26, 54, 82, 110, 138, 166],
        [6, 30, 58, 86, 114, 142, 170]
    };
}
