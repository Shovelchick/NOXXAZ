using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Noxxaz.Rendering;

/// <summary>How the finished picture is shown. Saved by number, so add new modes at the end.</summary>
public enum DisplayMode { Procedural, Fancy, Cga, Ega, Vga }

/// <summary>Holds the finished frame to a style's colours, at full resolution and without dithering.</summary>
/// <remarks>A 32×32×32 table holds the nearest palette colour for every input colour.</remarks>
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

        void main()
        {
            vec3 colour = texture2D(ps_s0, vTexCoord0.xy).rgb;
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
        _tables[DisplayMode.Cga] = Table(RetroStyle.Cga.Palette);
        _tables[DisplayMode.Ega] = Table(RetroStyle.Ega.Palette);
        _tables[DisplayMode.Vga] = Table(RetroStyle.Vga.Palette);
    }

    /// <summary>The effect to draw the frame with, or null when the mode keeps its own colours.</summary>
    public Effect? For(DisplayMode mode)
    {
        if (!_tables.TryGetValue(mode, out var table)) return null;
        _effect.Parameters["Table"].SetValue(table);
        _device.SamplerStates[1] = SamplerState.PointClamp;
        return _effect;
    }

    private Texture2D Table(Color[] palette)
    {
        var data = new Color[Levels * Levels * Levels];
        for (var g = 0; g < Levels; g++)
        for (var b = 0; b < Levels; b++)
        for (var r = 0; r < Levels; r++)
        {
            int red = r * 255 / (Levels - 1), green = g * 255 / (Levels - 1), blue = b * 255 / (Levels - 1);
            // Weighted by how sensitive the eye is to each channel.
            data[g * Levels * Levels + b * Levels + r] =
                palette.MinBy(c => 3 * Square(c.R - red) + 4 * Square(c.G - green) + 2 * Square(c.B - blue));
        }
        var table = new Texture2D(_device, Levels * Levels, Levels);
        table.SetData(data);
        return table;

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
