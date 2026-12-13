using System.Text;

namespace DMGoTravel.Application.Features.Reservations.Voucher;

/// <summary>
/// Codificador QR estándar ISO/IEC 18004 (Modo Byte UTF-8, Nivel L, Versiones 1–6) sin dependencias externas.
/// Produce matrices booleanas 100% escaneables para renderizado vectorial en PDF 1.4.
/// </summary>
public static class QrCodeMatrixEncoder
{
    private sealed record QrVersionSpec(
        int Version,
        int TotalCodewords,
        int EcCodewordsPerBlock,
        int NumBlocks,
        int[] AlignmentCenters);

    private static readonly QrVersionSpec[] VersionsL =
    [
        new(1, 26, 7, 1, []),
        new(2, 44, 10, 1, [6, 18]),
        new(3, 70, 15, 1, [6, 22]),
        new(4, 100, 20, 1, [6, 26]),
        new(5, 134, 26, 1, [6, 30]),
        new(6, 172, 18, 2, [6, 34])
    ];

    private static readonly byte[] GfExp = new byte[512];
    private static readonly byte[] GfLog = new byte[256];

    static QrCodeMatrixEncoder()
    {
        var x = 1;
        for (var i = 0; i < 255; i++)
        {
            GfExp[i] = (byte)x;
            GfLog[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0)
            {
                x ^= 0x11D;
            }
        }

        for (var i = 255; i < 512; i++)
        {
            GfExp[i] = GfExp[i - 255];
        }
    }

    public static bool[][] Encode(string text)
    {
        var payload = Encoding.UTF8.GetBytes(text);
        var spec = VersionsL.FirstOrDefault(s =>
        {
            var dataCodewords = s.TotalCodewords - (s.EcCodewordsPerBlock * s.NumBlocks);
            return payload.Length <= dataCodewords - 2;
        }) ?? throw new InvalidOperationException($"El contenido QR excede la capacidad máxima ({payload.Length} bytes).");

        var dataCodewordsCount = spec.TotalCodewords - (spec.EcCodewordsPerBlock * spec.NumBlocks);
        var dataBitsCapacity = dataCodewordsCount * 8;
        var bits = new List<int>(dataBitsCapacity);

        AppendBits(0b0100, 4, bits);
        AppendBits(payload.Length, 8, bits);
        foreach (var b in payload)
        {
            AppendBits(b, 8, bits);
        }

        AppendBits(0, Math.Min(4, dataBitsCapacity - bits.Count), bits);
        AppendBits(0, (8 - (bits.Count % 8)) % 8, bits);

        for (var padIdx = 0; bits.Count < dataBitsCapacity; padIdx++)
        {
            AppendBits(padIdx % 2 == 0 ? 0xEC : 0x11, 8, bits);
        }

        var dataCodewords = new byte[dataCodewordsCount];
        for (var i = 0; i < bits.Count; i++)
        {
            dataCodewords[i >> 3] |= (byte)(bits[i] << (7 - (i & 7)));
        }

        var blockDataLen = dataCodewordsCount / spec.NumBlocks;
        var dataBlocks = new byte[spec.NumBlocks][];
        var ecBlocks = new byte[spec.NumBlocks][];

        for (var b = 0; b < spec.NumBlocks; b++)
        {
            var slice = new byte[blockDataLen];
            Array.Copy(dataCodewords, b * blockDataLen, slice, 0, blockDataLen);
            dataBlocks[b] = slice;
            ecBlocks[b] = ComputeReedSolomonRemainder(slice, spec.EcCodewordsPerBlock);
        }

        var allCodewords = new byte[spec.TotalCodewords];
        var cursor = 0;
        for (var i = 0; i < blockDataLen; i++)
        {
            for (var b = 0; b < spec.NumBlocks; b++)
            {
                allCodewords[cursor++] = dataBlocks[b][i];
            }
        }

        for (var i = 0; i < spec.EcCodewordsPerBlock; i++)
        {
            for (var b = 0; b < spec.NumBlocks; b++)
            {
                allCodewords[cursor++] = ecBlocks[b][i];
            }
        }

        var size = (spec.Version * 4) + 17;
        var baseModules = CreateGrid(size);
        var isFunction = CreateGrid(size);

        void SetFunctionModule(int r, int c, bool dark)
        {
            if (r < 0 || r >= size || c < 0 || c >= size)
            {
                return;
            }

            baseModules[r][c] = dark;
            isFunction[r][c] = true;
        }

        void DrawFinder(int topR, int leftC)
        {
            for (var dr = -1; dr <= 7; dr++)
            {
                for (var dc = -1; dc <= 7; dc++)
                {
                    var r = topR + dr;
                    var c = leftC + dc;
                    var inOuter = dr is >= 0 and <= 6 && dc is >= 0 and <= 6;
                    var isRing = dr is 0 or 6 || dc is 0 or 6;
                    var isCenter = dr is >= 2 and <= 4 && dc is >= 2 and <= 4;
                    SetFunctionModule(r, c, inOuter && (isRing || isCenter));
                }
            }
        }

        DrawFinder(0, 0);
        DrawFinder(0, size - 7);
        DrawFinder(size - 7, 0);

        for (var i = 8; i < size - 8; i++)
        {
            SetFunctionModule(6, i, i % 2 == 0);
            SetFunctionModule(i, 6, i % 2 == 0);
        }

        var centers = spec.AlignmentCenters;
        for (var i = 0; i < centers.Length; i++)
        {
            for (var j = 0; j < centers.Length; j++)
            {
                if ((i == 0 && j == 0) ||
                    (i == 0 && j == centers.Length - 1) ||
                    (i == centers.Length - 1 && j == 0))
                {
                    continue;
                }

                var cr = centers[i];
                var cc = centers[j];
                for (var dr = -2; dr <= 2; dr++)
                {
                    for (var dc = -2; dc <= 2; dc++)
                    {
                        var dist = Math.Max(Math.Abs(dr), Math.Abs(dc));
                        SetFunctionModule(cr + dr, cc + dc, dist != 1);
                    }
                }
            }
        }

        DrawFormatBits(baseModules, isFunction, 0b01, 0);

        var bitIdx = 0;
        var totalBits = allCodewords.Length * 8;
        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            var upward = ((right + 1) & 2) == 0;
            for (var vert = 0; vert < size; vert++)
            {
                var r = upward ? size - 1 - vert : vert;
                for (var j = 0; j < 2; j++)
                {
                    var c = right - j;
                    if (!isFunction[r][c])
                    {
                        var dark = false;
                        if (bitIdx < totalBits)
                        {
                            dark = ((allCodewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) == 1;
                            bitIdx++;
                        }

                        baseModules[r][c] = dark;
                    }
                }
            }
        }

        var bestMask = 0;
        var bestScore = int.MaxValue;
        var bestModules = baseModules;

        for (var mask = 0; mask < 8; mask++)
        {
            var candidate = CloneGrid(baseModules);
            for (var r = 0; r < size; r++)
            {
                for (var c = 0; c < size; c++)
                {
                    if (!isFunction[r][c] && MaskCondition(mask, r, c))
                    {
                        candidate[r][c] = !candidate[r][c];
                    }
                }
            }

            DrawFormatBits(candidate, isFunction, 0b01, mask);
            var penalty = ComputePenaltyScore(candidate);
            if (penalty < bestScore)
            {
                bestScore = penalty;
                bestMask = mask;
                bestModules = candidate;
            }
        }

        DrawFormatBits(bestModules, isFunction, 0b01, bestMask);
        return bestModules;
    }

    private static bool[][] CreateGrid(int size)
    {
        var grid = new bool[size][];
        for (var i = 0; i < size; i++)
        {
            grid[i] = new bool[size];
        }

        return grid;
    }

    private static bool[][] CloneGrid(bool[][] source)
    {
        var clone = new bool[source.Length][];
        for (var i = 0; i < source.Length; i++)
        {
            clone[i] = (bool[])source[i].Clone();
        }

        return clone;
    }

    private static byte GfMultiply(byte a, byte b) =>
        a == 0 || b == 0 ? (byte)0 : GfExp[GfLog[a] + GfLog[b]];

    private static byte[] BuildReedSolomonDivisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        byte root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                result[j] = GfMultiply(result[j], root);
                if (j + 1 < degree)
                {
                    result[j] ^= result[j + 1];
                }
            }

            root = GfMultiply(root, 0x02);
        }

        return result;
    }

    private static byte[] ComputeReedSolomonRemainder(byte[] data, int ecDegree)
    {
        var divisor = BuildReedSolomonDivisor(ecDegree);
        var remainder = new byte[ecDegree];
        foreach (var t in data)
        {
            var factor = (byte)(t ^ remainder[0]);
            Array.Copy(remainder, 1, remainder, 0, ecDegree - 1);
            remainder[ecDegree - 1] = 0;
            for (var j = 0; j < ecDegree; j++)
            {
                remainder[j] ^= GfMultiply(divisor[j], factor);
            }
        }

        return remainder;
    }

    private static void AppendBits(int val, int len, List<int> bits)
    {
        for (var i = len - 1; i >= 0; i--)
        {
            bits.Add((val >> i) & 1);
        }
    }

    private static int ComputeFormatBits(int ecFormatBits, int mask)
    {
        var data = (ecFormatBits << 3) | mask;
        var rem = data;
        for (var i = 0; i < 10; i++)
        {
            rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        }

        return ((data << 10) | rem) ^ 0x5412;
    }

    private static void DrawFormatBits(bool[][] modules, bool[][] isFunction, int ecFormatBits, int mask)
    {
        var size = modules.Length;
        var bits = ComputeFormatBits(ecFormatBits, mask);
        bool GetBit(int i) => ((bits >> i) & 1) == 1;

        for (var i = 0; i <= 5; i++)
        {
            modules[i][8] = GetBit(i);
            isFunction[i][8] = true;
        }

        modules[7][8] = GetBit(6);
        isFunction[7][8] = true;
        modules[8][8] = GetBit(7);
        isFunction[8][8] = true;
        modules[8][7] = GetBit(8);
        isFunction[8][7] = true;
        for (var i = 9; i < 15; i++)
        {
            modules[8][14 - i] = GetBit(i);
            isFunction[8][14 - i] = true;
        }

        for (var i = 0; i < 8; i++)
        {
            modules[8][size - 1 - i] = GetBit(i);
            isFunction[8][size - 1 - i] = true;
        }

        for (var i = 8; i < 15; i++)
        {
            modules[size - 15 + i][8] = GetBit(i);
            isFunction[size - 15 + i][8] = true;
        }

        modules[size - 8][8] = true;
        isFunction[size - 8][8] = true;
    }

    private static bool MaskCondition(int mask, int r, int c) => mask switch
    {
        0 => (r + c) % 2 == 0,
        1 => r % 2 == 0,
        2 => c % 3 == 0,
        3 => (r + c) % 3 == 0,
        4 => ((r / 2) + (c / 3)) % 2 == 0,
        5 => ((r * c) % 2) + ((r * c) % 3) == 0,
        6 => (((r * c) % 2) + ((r * c) % 3)) % 2 == 0,
        _ => (((r + c) % 2) + ((r * c) % 3)) % 2 == 0
    };

    private static int ComputePenaltyScore(bool[][] modules)
    {
        var size = modules.Length;
        var score = 0;

        for (var r = 0; r < size; r++)
        {
            var runColor = modules[r][0];
            var runLen = 1;
            for (var c = 1; c < size; c++)
            {
                if (modules[r][c] == runColor)
                {
                    runLen++;
                    if (runLen == 5) score += 3;
                    else if (runLen > 5) score += 1;
                }
                else
                {
                    runColor = modules[r][c];
                    runLen = 1;
                }
            }
        }

        for (var c = 0; c < size; c++)
        {
            var runColor = modules[0][c];
            var runLen = 1;
            for (var r = 1; r < size; r++)
            {
                if (modules[r][c] == runColor)
                {
                    runLen++;
                    if (runLen == 5) score += 3;
                    else if (runLen > 5) score += 1;
                }
                else
                {
                    runColor = modules[r][c];
                    runLen = 1;
                }
            }
        }

        for (var r = 0; r < size - 1; r++)
        {
            for (var c = 0; c < size - 1; c++)
            {
                var color = modules[r][c];
                if (modules[r][c + 1] == color &&
                    modules[r + 1][c] == color &&
                    modules[r + 1][c + 1] == color)
                {
                    score += 3;
                }
            }
        }

        var dark = 0;
        for (var r = 0; r < size; r++)
        {
            for (var c = 0; c < size; c++)
            {
                if (modules[r][c]) dark++;
            }
        }

        var total = size * size;
        var k = ((Math.Abs((dark * 20) - (total * 10)) + total - 1) / total) - 1;
        score += Math.Max(0, k) * 10;
        return score;
    }
}
