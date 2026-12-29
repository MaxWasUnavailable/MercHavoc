using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MercHavoc.Core.Maps;

/// <summary>
///     A pattern of overlapping waves, the same each time and without a seam where it repeats. Its values lie around 0, most of
///     them between -2 and 2.
/// </summary>
public sealed class WaveField
{
    /// <summary>Its values a side.</summary>
    public const int Size = 512;

    /// <summary>The values a unit, as many as the game's ground has pixels.</summary>
    public const int PerUnit = 8;

    /// <summary>The units a side.</summary>
    public const float Width = (float)Size / PerUnit;

    private readonly float[] _values = new float[Size * Size];

    /// <param name="seed">What tells it from other patterns.</param>
    /// <param name="waves">How many waves it is made of.</param>
    /// <param name="shortest">The least length of a wave in units.</param>
    /// <param name="longest">The greatest length of a wave in units.</param>
    /// <param name="heading">Where the waves run, in degrees from the x axis.</param>
    /// <param name="spread">How far they stray from it: the standard deviation in degrees.</param>
    public WaveField(int seed, int waves, float shortest, float longest, float heading, float spread)
    {
        var random = new Random(seed);
        var used = new HashSet<(int, int)>();
        // A wave is a sum of products of a value of the column and one of the row.
        var columns = new float[2 * waves][];
        var rows = new float[2 * waves][];
        while (used.Count < waves)
        {
            var length = shortest * Math.Pow(longest / shortest, random.NextDouble());
            var angle = (heading + spread * Normal(random)) * Math.PI / 180;
            int x = (int)Math.Round(Width / length * Math.Cos(angle)), y = (int)Math.Round(Width / length * Math.Sin(angle));
            var phase = random.NextDouble() * 2 * Math.PI;
            if ((x, y) == (0, 0) || !used.Add((x, y)))
                continue;
            var height = Width / Math.Sqrt(x * x + y * y);
            var wave = 2 * (used.Count - 1);
            (columns[wave], rows[wave]) = (Along(x, phase, height), Along(y, Math.PI / 2, 1));
            (columns[wave + 1], rows[wave + 1]) = (Along(x, phase + Math.PI / 2, height), Along(y, 0, 1));
        }

        Parallel.For(0, Size, y =>
        {
            for (var wave = 0; wave < columns.Length; wave++)
            {
                var column = columns[wave];
                var row = rows[wave][y];
                for (var x = 0; x < Size; x++)
                    _values[y * Size + x] += column[x] * row;
            }
        });

        var sum = 0d;
        foreach (var value in _values)
            sum += value * value;
        var scale = (float)(1 / Math.Sqrt(sum / _values.Length));
        for (var i = 0; i < _values.Length; i++)
            _values[i] *= scale;
    }

    /// <summary>The value at a column and a row, which go on beyond its sides.</summary>
    public float this[int x, int y] => _values[(y & (Size - 1)) * Size + (x & (Size - 1))];

    private static float[] Along(int times, double phase, double height)
    {
        var values = new float[Size];
        for (var i = 0; i < Size; i++)
            values[i] = (float)(height * Math.Sin(2 * Math.PI * times * i / Size + phase));
        return values;
    }

    private static double Normal(Random random) => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
