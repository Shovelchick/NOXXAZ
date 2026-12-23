using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Nozzaz.Rendering;

/// <summary>How the finished picture is shown. Saved by number, so add new modes at the end.</summary>
public enum DisplayMode { Procedural, Fancy, Cga, Ega, Vga }

/// <summary>Redraws the finished frame in the colours of CGA, EGA or VGA, at full resolution.</summary>
/// <remarks>
/// A 32×32×32 table holds the nearest palette colour for every input colour. Its alpha holds how strongly
/// to apply the 4×4 ordered dither that stands in for the missing shades.
/// </remarks>
public sealed class RetroFilter : IDisposable
{
    private const int Levels = 32;

    // Written for MonoGame's OpenGL backend; the names match the outputs of SpriteBatch's vertex shader.
    private const string Shader = """
        #ifdef GL_ES
        precision mediump float;
        #endif
        uniform sampler2D ps_s0;
        uniform sampler2D ps_s1;
        varying vec4 vFrontColor;
        varying vec4 vTexCoord0;

        float bayer2(vec2 p) { p = floor(p); return fract(p.x / 2.0 + p.y * p.y * 0.75); }

        void main()
        {
            float spread = texture2D(ps_s1, vec2(0.5 / 1024.0, 0.5 / 32.0)).a;
            float threshold = bayer2(0.5 * gl_FragCoord.xy) * 0.25 + bayer2(gl_FragCoord.xy) - 0.46875;
            vec3 colour = clamp(texture2D(ps_s0, vTexCoord0.xy).rgb + threshold * spread, 0.0, 1.0);
            vec3 cell = floor(colour * 31.0 + 0.5);
            vec2 at = vec2((cell.b * 32.0 + cell.r + 0.5) / 1024.0, (cell.g + 0.5) / 32.0);
            gl_FragColor = vec4(texture2D(ps_s1, at).rgb, 1.0);
        }
        """;

    private readonly GraphicsDevice _device;
    private readonly Effect _effect;
    private readonly Dictionary<DisplayMode, Texture2D> _tables = [];

    public RetroFilter(GraphicsDevice device)
    {
        _device = device;
        _effect = new Effect(device, Compile());
        _tables[DisplayMode.Cga] = Table(Cga(), 0.5f, 0.88f);
        _tables[DisplayMode.Ega] = Table(Ega(), 0.25f, 1);
        _tables[DisplayMode.Vga] = Table(Vga(), 0.06f, 1);
    }

    /// <summary>The effect to draw the frame with, or null when the mode keeps its own colours.</summary>
    public Effect? For(DisplayMode mode)
    {
        if (!_tables.TryGetValue(mode, out var table)) return null;
        _effect.Parameters["Table"].SetValue(table);
        _device.SamplerStates[1] = SamplerState.PointClamp;
        return _effect;
    }

    /// <summary>CGA's 320×200 palette 1 in high intensity: black, cyan, magenta and white.</summary>
    private static Color[] Cga() => [Color.Black, new(0x55, 0xFF, 0xFF), new(0xFF, 0x55, 0xFF), Color.White];

    /// <summary>The 16 default EGA colours.</summary>
    private static Color[] Ega() =>
    [
        new(0x00, 0x00, 0x00), new(0x00, 0x00, 0xAA), new(0x00, 0xAA, 0x00), new(0x00, 0xAA, 0xAA),
        new(0xAA, 0x00, 0x00), new(0xAA, 0x00, 0xAA), new(0xAA, 0x55, 0x00), new(0xAA, 0xAA, 0xAA),
        new(0x55, 0x55, 0x55), new(0x55, 0x55, 0xFF), new(0x55, 0xFF, 0x55), new(0x55, 0xFF, 0xFF),
        new(0xFF, 0x55, 0x55), new(0xFF, 0x55, 0xFF), new(0xFF, 0xFF, 0x55), new(0xFF, 0xFF, 0xFF),
    ];

    /// <summary>VGA's default 256-colour palette, as set by mode 13h.</summary>
    /// <remarks>
    /// The 16 EGA colours, 16 greys, then a 24-step hue wheel at three brightnesses and three saturations.
    /// The last eight entries are black, so they are left out.
    /// </remarks>
    private static Color[] Vga()
    {
        // The hardware takes six bits a channel.
        static int Eight(int six) => six * 255 / 63;

        var colours = new List<Color>(Ega());
        foreach (var grey in (int[])[0, 5, 8, 11, 14, 17, 20, 24, 28, 32, 36, 40, 45, 50, 56, 63])
            colours.Add(new Color(Eight(grey), Eight(grey), Eight(grey)));

        // Each row is the five channel levels, weakest to strongest, of one hue wheel.
        int[][] wheels =
        [
            [0, 16, 31, 47, 63], [31, 39, 47, 55, 63], [45, 49, 54, 58, 63],
            [0, 7, 14, 21, 28], [14, 17, 21, 24, 28], [20, 22, 24, 26, 28],
            [0, 4, 8, 12, 16], [8, 10, 12, 14, 16], [11, 12, 13, 15, 16],
        ];
        foreach (var level in wheels)
        for (var hue = 0; hue < 24; hue++)
        {
            // A channel climbs for four steps, holds for eight, falls for four and rests for eight.
            int At(int shift) => Eight(level[Math.Clamp(8 - Math.Abs((hue + shift) % 24 - 8), 0, 4)]);
            colours.Add(new Color(At(8), At(16), At(0)));
        }
        return [.. colours];
    }

    /// <param name="lift">Below 1, brightens dark colours before matching, so that they are not all lost to black.</param>
    private Texture2D Table(Color[] palette, float spread, float lift)
    {
        var data = new Color[Levels * Levels * Levels];
        for (var g = 0; g < Levels; g++)
        for (var b = 0; b < Levels; b++)
        for (var r = 0; r < Levels; r++)
        {
            int red = Lifted(r), green = Lifted(g), blue = Lifted(b);
            // Weighted by how sensitive the eye is to each channel.
            var nearest = palette.MinBy(c => 3 * Square(c.R - red) + 4 * Square(c.G - green) + 2 * Square(c.B - blue));
            nearest.A = (byte)(spread * 255);
            data[g * Levels * Levels + b * Levels + r] = nearest;
        }
        var table = new Texture2D(_device, Levels * Levels, Levels);
        table.SetData(data);
        return table;

        int Lifted(int level) => (int)(MathF.Pow(level / (Levels - 1f), lift) * 255);
        static int Square(int x) => x * x;
    }

    /// <summary>Wraps the shader in MonoGame's effect file format (version 11), so no shader compiler is needed.</summary>
    private static byte[] Compile()
    {
        using var stream = new MemoryStream();
        using var file = new BinaryWriter(stream);
        file.Write("MGFX"u8);
        file.Write((byte)11);       // format version
        file.Write((byte)0);        // OpenGL
        file.Write(0x4E5A5A01);     // cache key
        file.Write(0);              // no constant buffers

        file.Write(1);              // one pixel shader
        file.Write(false);
        file.Write("RetroFilter");
        file.Write("main");
        var code = System.Text.Encoding.ASCII.GetBytes(Shader);
        file.Write(code.Length);
        file.Write(code);
        file.Write((byte)2);        // samplers
        for (byte slot = 0; slot < 2; slot++)
        {
            file.Write((byte)0);    // 2D
            file.Write(slot);       // texture slot
            file.Write(slot);       // sampler slot
            file.Write(false);      // no sampler state of its own
            file.Write($"ps_s{slot}");
            file.Write(slot);       // parameter index
        }
        file.Write((byte)0);        // constant buffers
        file.Write((byte)0);        // vertex attributes

        file.Write(2);              // parameters
        foreach (var name in new[] { "Frame", "Table" })
        {
            file.Write((byte)3);    // object
            file.Write((byte)7);    // Texture2D
            file.Write(name);
            file.Write("");         // semantic
            file.Write(0);          // annotations
            file.Write((byte)0);    // rows
            file.Write((byte)0);    // columns
            file.Write(0);          // elements
            file.Write(0);          // members
        }

        file.Write(1);              // one technique with one pass
        file.Write("Retro");
        file.Write(0);
        file.Write(1);
        file.Write("P0");
        file.Write(0);
        file.Write(-1);             // keep SpriteBatch's vertex shader
        file.Write(0);              // pixel shader 0
        file.Write(false);          // blend, depth and rasteriser states are SpriteBatch's
        file.Write(false);
        file.Write(false);
        file.Write("MGFX"u8);
        file.Flush();
        return stream.ToArray();
    }

    public void Dispose()
    {
        foreach (var table in _tables.Values) table.Dispose();
        _effect.Dispose();
    }
}
