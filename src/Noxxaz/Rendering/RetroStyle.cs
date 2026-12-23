using Microsoft.Xna.Framework;

namespace Noxxaz.Rendering;

/// <summary>The three colours of a block: its top, the side facing the camera's left, and the one facing back.</summary>
public readonly record struct Faces(Color Top, Color Side, Color Front);

/// <param name="Floor">The deck plates; <paramref name="Edge"/> and <paramref name="Seam"/> bevel them.</param>
/// <param name="Barrier">The walls across the course, which have to stand out from the walls beside it.</param>
public sealed record Scheme(Color Sky, Color Floor, Color Edge, Color Seam, Faces Wall, Faces Barrier, Color Trim, Color Shadow);

/// <summary>
/// The look of a period adapter: the game is drawn for its palette, with colours chosen for each surface,
/// hard edges and no dithering.
/// </summary>
public abstract class RetroStyle(Color[] palette)
{
    public static readonly RetroStyle Cga = new CgaStyle(), Ega = new EgaStyle(), Vga = new VgaStyle();

    private readonly Dictionary<int, Color> _nearest = [];

    public Color[] Palette { get; } = palette;

    /// <summary>Whether panels may tint what is behind them; with few colours they have to be solid.</summary>
    public virtual bool Translucent => false;

    /// <summary>Whether floors and walls keep their photo textures, repainted in the palette.</summary>
    public virtual bool Textured => false;

    /// <summary>How far to average neighbouring pixels when repainting a picture, to clear away fine grain.</summary>
    public virtual int Smoothing => 2;

    public abstract Scheme For(Theme theme, string name);

    /// <summary>The colour of a model's triangle, given its own colour and how squarely it faces the light.</summary>
    public abstract Color Shade(Color colour, float facing);

    /// <summary>The colour that stands for this one in a painted picture.</summary>
    public virtual Color Choose(int r, int g, int b) => Nearest(r, g, b);

    /// <summary>A shot, star or marker.</summary>
    public virtual Color Effect(Color colour) => Nearest(colour.R, colour.G, colour.B);

    /// <summary>A spark or puff of smoke, by how far through its life it is (0 to 1).</summary>
    public abstract Color Particle(float age, bool smoke);

    /// <summary>Lettering.</summary>
    public virtual Color Text(Color colour) => colour;

    /// <summary>A flat rectangle of the instruments or a menu.</summary>
    public virtual Color Panel(Color colour) => colour;

    /// <summary>The nearest colour of the palette, opaque.</summary>
    protected Color Nearest(int r, int g, int b)
    {
        var key = (r >> 2) << 12 | (g >> 2) << 6 | b >> 2;
        if (_nearest.TryGetValue(key, out var found)) return found;
        var distance = int.MaxValue;
        foreach (var c in Palette)
        {
            int dr = c.R - r, dg = c.G - g, db = c.B - b;
            var d = 3 * dr * dr + 4 * dg * dg + 2 * db * db;
            if (d < distance) (found, distance) = (c, d);
        }
        return _nearest[key] = found;
    }

    protected static (float Hue, float Saturation, float Value) Hsv(Color c)
    {
        float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
        var max = Math.Max(r, Math.Max(g, b));
        var range = max - Math.Min(r, Math.Min(g, b));
        if (range <= 0) return (0, 0, max);
        var hue = max == r ? (g - b) / range : max == g ? (b - r) / range + 2 : (r - g) / range + 4;
        return ((hue * 60 + 360) % 360, range / max, max);
    }
}

/// <summary>Black, cyan, magenta and white: bright things on black floors, so that they can be told apart.</summary>
public sealed class CgaStyle() : RetroStyle([Black, Cyan, Magenta, White])
{
    public static readonly Color Black = new(0, 0, 0), Cyan = new(97, 239, 236), Magenta = new(255, 48, 255),
        White = new(225, 225, 225);

    public override Scheme For(Theme theme, string name)
    {
        var (line, wall, barrier) = name switch
        {
            "canyon" => (Magenta, new Faces(White, Magenta, Black), new Faces(White, Cyan, Magenta)),
            "ice" => (Cyan, new Faces(White, Cyan, Black), new Faces(White, Magenta, Cyan)),
            "space" => (Magenta, new Faces(White, Magenta, Cyan), new Faces(White, Magenta, Cyan)),
            "core" => (Magenta, new Faces(Magenta, Black, Magenta), new Faces(White, Cyan, Magenta)),
            _ => (Cyan, new Faces(Cyan, Magenta, Black), new Faces(White, Magenta, Cyan)),
        };
        return new(Black, Black, line, Black, wall, barrier, White, Magenta);
    }

    public override Color Shade(Color colour, float facing)
    {
        var (hue, saturation, value) = Hsv(colour);
        // Warm colours turn magenta and cool ones cyan, so that the enemies, mostly red, differ from the ships.
        var own = saturation < 0.25f ? (value > 0.4f ? White : Cyan) : hue is > 70 and < 250 ? Cyan : Magenta;
        if (facing > 0.7f) return White;
        if (facing > 0.15f) return own;
        return own == Magenta ? Cyan : Magenta;
    }

    public override Color Choose(int r, int g, int b)
    {
        var (hue, saturation, value) = Hsv(new Color(r, g, b));
        if (value < 0.17f) return Black;
        if (value > 0.75f && saturation < 0.35f) return White;
        if (saturation < 0.2f) return value > 0.5f ? Cyan : value > 0.3f ? Magenta : Black;
        return hue is > 70 and < 250 ? Cyan : Magenta;
    }

    public override Color Effect(Color colour)
    {
        var (hue, saturation, value) = Hsv(colour);
        if (value < 0.2f) return Magenta;
        return saturation < 0.25f ? White : hue is > 70 and < 250 ? Cyan : Magenta;
    }

    public override Color Particle(float age, bool smoke) =>
        smoke ? Magenta : age < 0.3f ? White : age < 0.6f ? Cyan : Magenta;

    // Unchosen and unready items are grey elsewhere; here magenta marks them.
    public override Color Text(Color colour)
    {
        var (_, saturation, value) = Hsv(colour);
        return saturation < 0.2f && value < 0.7f ? Magenta : Effect(colour);
    }

    public override Color Panel(Color colour) =>
        colour.R + colour.G + colour.B < 24 || colour.A < 80 ? Black : colour.A < 200 ? Magenta : Effect(colour);
}

/// <summary>Sixteen solid colours, with a light, plain and shadow tone for each surface.</summary>
public sealed class EgaStyle() : RetroStyle(Colours)
{
    private static readonly Color Black = new(0x00, 0x00, 0x00), Blue = new(0x00, 0x00, 0xAA), Green = new(0x00, 0xAA, 0x00),
        Cyan = new(0x00, 0xAA, 0xAA), Red = new(0xAA, 0x00, 0x00), Magenta = new(0xAA, 0x00, 0xAA),
        Brown = new(0xAA, 0x55, 0x00), LightGray = new(0xAA, 0xAA, 0xAA), DarkGray = new(0x55, 0x55, 0x55),
        LightBlue = new(0x55, 0x55, 0xFF), LightGreen = new(0x55, 0xFF, 0x55), LightCyan = new(0x55, 0xFF, 0xFF),
        LightRed = new(0xFF, 0x55, 0x55), LightMagenta = new(0xFF, 0x55, 0xFF), Yellow = new(0xFF, 0xFF, 0x55),
        White = new(0xFF, 0xFF, 0xFF);

    public static Color[] Colours =>
    [
        Black, Blue, Green, Cyan, Red, Magenta, Brown, LightGray,
        DarkGray, LightBlue, LightGreen, LightCyan, LightRed, LightMagenta, Yellow, White,
    ];

    public override Scheme For(Theme theme, string name)
    {
        (Color Floor, Color Edge, Color Seam, Faces Wall, Color Trim) s = name switch
        {
            "canyon" => (Brown, Yellow, Red, new Faces(Yellow, Brown, Red), LightRed),
            "ice" => (Cyan, LightCyan, Blue, new Faces(White, LightCyan, LightBlue), White),
            "space" => (Blue, LightBlue, Black, new Faces(LightMagenta, Magenta, Blue), LightMagenta),
            "core" => (DarkGray, Magenta, Black, new Faces(LightMagenta, Magenta, Red), LightRed),
            _ => (DarkGray, LightGray, Black, new Faces(LightGray, LightBlue, Blue), LightCyan),
        };
        return new(Black, s.Floor, s.Edge, s.Seam, s.Wall, s.Wall, s.Trim, Black);
    }

    public override Color Shade(Color colour, float facing)
    {
        var (hue, saturation, value) = Hsv(colour);
        Color[] ramp = saturation < 0.25f
            ? value > 0.45f ? [White, LightGray, DarkGray] : [LightGray, DarkGray, Black]
            : hue switch
            {
                < 18 or >= 335 => [LightRed, Red, DarkGray],
                < 45 => [Yellow, Brown, Red],
                < 70 => [Yellow, Yellow, Brown],
                < 160 => [LightGreen, Green, DarkGray],
                < 205 => [LightCyan, Cyan, Blue],
                < 260 => [LightBlue, Blue, DarkGray],
                _ => [LightMagenta, Magenta, Blue],
            };
        return ramp[facing > 0.7f ? 0 : facing > 0.15f ? 1 : 2];
    }

    // Greys for neutral areas, otherwise the dark or bright version of the hue, so that dusk turns blue, not grey.
    public override Color Choose(int r, int g, int b)
    {
        var (hue, saturation, value) = Hsv(new Color(r, g, b));
        if (value < 0.11f) return Black;
        if (saturation < 0.18f || value < 0.2f && saturation < 0.35f)
            return value < 0.2f ? Black : value < 0.45f ? DarkGray : value < 0.78f ? LightGray : White;

        // Skin and other warm mid-tones have no true colour of their own.
        if (hue is >= 10 and < 45 && saturation < 0.55f && value > 0.5f)
            return value > 0.9f ? Yellow : value > 0.68f ? LightRed : Brown;
        if (saturation < 0.35f && value > 0.85f) return White;

        var bright = value > 0.68f;
        return hue switch
        {
            < 18 or >= 335 => bright ? LightRed : Red,
            < 45 => value > 0.85f ? Yellow : Brown,
            < 70 => bright ? Yellow : Brown,
            < 160 => bright ? LightGreen : Green,
            < 200 => bright ? LightCyan : Cyan,
            < 260 => bright ? LightBlue : Blue,
            _ => bright ? LightMagenta : Magenta,
        };
    }

    public override Color Particle(float age, bool smoke) =>
        smoke ? (age < 0.5f ? DarkGray : Black) : age < 0.2f ? White : age < 0.45f ? Yellow : age < 0.7f ? LightRed : Red;

    public override Color Panel(Color colour) =>
        colour.R + colour.G + colour.B < 24 ? Black : Nearest(colour.R, colour.G, colour.B);
}

/// <summary>The default 256 colours of mode 13h: cleaned-up textures and several steps of shade.</summary>
public sealed class VgaStyle() : RetroStyle(Colours())
{
    public override bool Translucent => true;
    public override bool Textured => true;
    public override int Smoothing => 1;

    private static Color[] Colours()
    {
        var colours = new List<Color>(EgaStyle.Colours);
        foreach (var grey in (int[])[0x00, 0x10, 0x20, 0x35, 0x45, 0x55, 0x65, 0x75, 0x8A, 0x9A, 0xAA, 0xBA, 0xCA, 0xDF, 0xEF, 0xFF])
            colours.Add(new Color(grey, grey, grey));

        // Each row is the five channel levels of one 24-step hue wheel: three brightnesses by three saturations.
        // The last eight entries of the palette are black, so they are left out.
        int[][] wheels =
        [
            [0x00, 0x41, 0x82, 0xBE, 0xFF], [0x82, 0x9E, 0xBE, 0xDF, 0xFF], [0xBA, 0xCA, 0xDF, 0xEF, 0xFF],
            [0x00, 0x1C, 0x39, 0x55, 0x71], [0x39, 0x45, 0x55, 0x61, 0x71], [0x51, 0x59, 0x61, 0x69, 0x71],
            [0x00, 0x10, 0x20, 0x31, 0x41], [0x20, 0x28, 0x31, 0x39, 0x41], [0x2D, 0x31, 0x35, 0x3D, 0x41],
        ];
        foreach (var level in wheels)
        for (var hue = 0; hue < 24; hue++)
        {
            // A channel climbs for four steps, holds for eight, falls for four and rests for eight.
            int At(int shift) => level[Math.Clamp(8 - Math.Abs((hue + shift) % 24 - 8), 0, 4)];
            colours.Add(new Color(At(8), At(16), At(0)));
        }
        return [.. colours];
    }

    public override Scheme For(Theme theme, string name)
    {
        Color Tone(Color c, float by) => Nearest(Math.Min(255, (int)(c.R * by)), Math.Min(255, (int)(c.G * by)), Math.Min(255, (int)(c.B * by)));
        Faces Block(Color c) => new(Tone(c, 1.3f), Tone(c, 0.95f), Tone(c, 0.6f));
        var wall = Block(theme.WallTint);
        return new(Tone(theme.Sky, 1), theme.FloorTint, Tone(theme.FloorTint, 1.35f), Tone(theme.FloorTint, 0.45f),
            wall, wall, theme.Trim, Color.Black);
    }

    public override Color Shade(Color colour, float facing)
    {
        var by = facing > 0.85f ? 1.2f : facing > 0.55f ? 1f : facing > 0.2f ? 0.8f : facing > -0.2f ? 0.62f : 0.45f;
        return Nearest(Math.Min(255, (int)(colour.R * by)), Math.Min(255, (int)(colour.G * by)), Math.Min(255, (int)(colour.B * by)));
    }

    public override Color Particle(float age, bool smoke)
    {
        if (smoke) return age < 0.35f ? new(0x65, 0x65, 0x65) : age < 0.7f ? new(0x45, 0x45, 0x45) : new(0x35, 0x35, 0x35);
        Color[] fire = [new(255, 255, 255), new(255, 255, 0x82), new(255, 255, 0), new(255, 0xBE, 0), new(255, 0x82, 0),
            new(255, 0x41, 0), new(255, 0, 0), new(0xAA, 0, 0), new(0x71, 0, 0)];
        return fire[Math.Clamp((int)(age * fire.Length), 0, fire.Length - 1)];
    }
}
