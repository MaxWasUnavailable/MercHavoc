using System.Collections.Generic;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The pictures of the objective marks, white and each made once: a shield, a crosshair, a pin and a case, in 11 by 11
///     cells for the tac map and 7 by 7 for the radar, and in the field the larger one in a frame of the size and shape of the
///     game's strike target.
/// </summary>
internal static class MarkPictures
{
    // The tac map draws a marker's texture over 24 units, so a cell is 1.5 units: 2 pixels at 1440p.
    private const int MapCells = 16;
    private const int FieldCells = 23;

    // The game scales the field mark by three, so a cell is an eighth of a unit of the map.
    private const float FieldCellsPerUnit = 24f;

    private static readonly Dictionary<ObjectiveTask, string[]> Shapes = new()
    {
        [ObjectiveTask.Defend] =
        [
            "##.#####.##",
            "###########",
            "######...##",
            "######...##",
            "######...##",
            "######...##",
            ".#####..##.",
            ".#####..##.",
            "..####.##..",
            "...#####...",
            ".....#....."
        ],
        [ObjectiveTask.Attack] =
        [
            ".....#.....",
            "..#######..",
            ".##..#..##.",
            ".#.......#.",
            ".#.......#.",
            "###..#..###",
            ".#.......#.",
            ".#.......#.",
            ".##..#..##.",
            "..#######..",
            ".....#....."
        ],
        [ObjectiveTask.Move] =
        [
            "...#####...",
            "..#######..",
            ".###...###.",
            ".##.....##.",
            ".##.....##.",
            ".###...###.",
            "..#######..",
            "...#####...",
            "....###....",
            "....###....",
            ".....#....."
        ],
        [ObjectiveTask.Use] =
        [
            "....###....",
            "...#...#...",
            "###########",
            "#.........#",
            "#.........#",
            "####...####",
            "####...####",
            "#.........#",
            "#.........#",
            "#.........#",
            "###########"
        ]
    };

    private static readonly Dictionary<ObjectiveTask, string[]> SmallShapes = new()
    {
        [ObjectiveTask.Defend] =
        [
            "#######",
            "#######",
            "#######",
            "#######",
            ".#####.",
            "..###..",
            "...#..."
        ],
        [ObjectiveTask.Attack] =
        [
            "...#...",
            ".#####.",
            ".#...#.",
            "###.###",
            ".#...#.",
            ".#####.",
            "...#..."
        ],
        [ObjectiveTask.Move] =
        [
            "..###..",
            ".#####.",
            ".##.##.",
            ".#####.",
            "..###..",
            "...#...",
            "...#..."
        ],
        [ObjectiveTask.Use] =
        [
            "..###..",
            "..#.#..",
            "#######",
            "#.....#",
            "###.###",
            "#.....#",
            "#######"
        ]
    };

    private static readonly Dictionary<ObjectiveTask, Texture2D> Maps = new();
    private static readonly Dictionary<ObjectiveTask, Texture2D> Rims = new();
    private static readonly Dictionary<ObjectiveTask, Sprite> Radars = new();
    private static readonly Dictionary<ObjectiveTask, Sprite> Fields = new();
    private static Sprite? _frame;

    /// <summary>The mark of <paramref name="task" /> with a clear margin, for the tac map.</summary>
    public static Texture2D Map(ObjectiveTask task)
    {
        if (!Maps.TryGetValue(task, out var texture))
            Maps[task] = texture = Texture($"Mark {task}", Placed(Shapes[task], MapCells));
        return texture;
    }

    /// <summary>The cells round the mark <see cref="Map" /> gives, and the mark's own.</summary>
    public static Texture2D MapRim(ObjectiveTask task)
    {
        if (!Rims.TryGetValue(task, out var texture))
            Rims[task] = texture = Texture($"Mark {task} rim", Grown(Placed(Shapes[task], MapCells)));
        return texture;
    }

    /// <summary>The mark of <paramref name="task" /> for the radar.</summary>
    public static Sprite Radar(ObjectiveTask task)
    {
        if (!Radars.TryGetValue(task, out var sprite))
            Radars[task] = sprite = Sprite($"Radar mark {task}", Placed(SmallShapes[task], SmallShapes[task].Length), 1f);
        return sprite;
    }

    /// <summary>The mark of <paramref name="task" /> in the frame, for the field.</summary>
    public static Sprite Field(ObjectiveTask task)
    {
        if (!Fields.TryGetValue(task, out var sprite))
            Fields[task] = sprite = Sprite($"Field mark {task}", Framed(Placed(Shapes[task], FieldCells)), FieldCellsPerUnit);
        return sprite;
    }

    /// <summary>The frame alone.</summary>
    public static Sprite Frame()
    {
        if (_frame == null)
            _frame = Sprite("Field mark frame", Framed(new bool[FieldCells, FieldCells]), FieldCellsPerUnit);
        return _frame;
    }

    // The shape in the middle of a square of cells, by column and by row from the bottom.
    private static bool[,] Placed(string[] shape, int size)
    {
        var cells = new bool[size, size];
        var margin = (size - shape.Length) / 2;
        for (var row = 0; row < shape.Length; row++)
        for (var column = 0; column < shape[row].Length; column++)
            cells[margin + column, size - 1 - margin - row] = shape[row][column] == '#';
        return cells;
    }

    // With a bar along each side, its ends bent inwards.
    private static bool[,] Framed(bool[,] cells)
    {
        const int last = FieldCells - 1;
        const int bend = 4;
        for (var i = bend; i <= last - bend; i++)
        {
            var inset = i is bend or last - bend ? 1 : 0;
            cells[i, inset] = cells[i, last - inset] = cells[inset, i] = cells[last - inset, i] = true;
        }

        return cells;
    }

    private static bool[,] Grown(bool[,] cells)
    {
        var size = cells.GetLength(0);
        var grown = new bool[size, size];
        for (var x = 0; x < size; x++)
        for (var y = 0; y < size; y++)
        for (var nearX = Mathf.Max(0, x - 1); nearX <= Mathf.Min(size - 1, x + 1); nearX++)
        for (var nearY = Mathf.Max(0, y - 1); nearY <= Mathf.Min(size - 1, y + 1); nearY++)
            grown[x, y] |= cells[nearX, nearY];
        return grown;
    }

    private static Sprite Sprite(string name, bool[,] cells, float cellsPerUnit)
    {
        var texture = Texture(name, cells);
        var sprite = UnityEngine.Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), cellsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static Texture2D Texture(string name, bool[,] cells)
    {
        int width = cells.GetLength(0), height = cells.GetLength(1);
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        for (var x = 0; x < width; x++)
        for (var y = 0; y < height; y++)
            texture.SetPixel(x, y, cells[x, y] ? Color.white : Color.clear);
        texture.Apply(false, true);
        return texture;
    }
}
