using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Noxxaz.Rendering;

public sealed record Model3D(string Name, VertexBuffer Vertices, IndexBuffer Indices, Texture2D Textured, Texture2D Flat);

/// <summary>Loads the baked models, textures and images straight from the Content folder.</summary>
public sealed class Assets : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly Dictionary<string, Texture2D?> _textures = [];
    private readonly Dictionary<string, Model3D> _models = [];
    private readonly Dictionary<(RetroStyle, string), Texture2D?> _repainted = [];
    private readonly Dictionary<(RetroStyle, string), VertexBuffer> _painted = [];
    private readonly Dictionary<string, (VertexPositionNormalTexture[] Vertices, int[] Indices)> _meshes = [];

    public Assets(GraphicsDevice device, string root)
    {
        _device = device;
        Root = root;
        White = new Texture2D(device, 1, 1);
        White.SetData([Color.White]);
        Glow = SoftDisc(64, 2.2f);
        Puff = SoftDisc(64, 1.1f);
        Disc = SoftDisc(32, 0);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(root, "Models"), "*.nzm"))
            _models[Path.GetFileNameWithoutExtension(path)] = LoadModel(path);
    }

    public string Root { get; }
    public Texture2D White { get; }
    public Texture2D Glow { get; }
    public Texture2D Puff { get; }
    /// <summary>A hard-edged round dot.</summary>
    public Texture2D Disc { get; }

    public Model3D Model(string name) => _models[name];

    /// <summary>A texture by path below Content, or null when that file has not been supplied.</summary>
    public Texture2D? Find(string relativePath)
    {
        if (_textures.TryGetValue(relativePath, out var cached)) return cached;
        var path = Path.Combine(Root, relativePath);
        Texture2D? texture = null;
        if (File.Exists(path))
        {
            using var stream = File.OpenRead(path);
            texture = Texture2D.FromStream(_device, stream, DefaultColorProcessors.PremultiplyAlpha);
        }
        return _textures[relativePath] = texture;
    }

    /// <summary>An image below Content redrawn in a style's colours, made on first use.</summary>
    public Texture2D? Repainted(string relativePath, RetroStyle style)
    {
        if (_repainted.TryGetValue((style, relativePath), out var cached)) return cached;
        Texture2D? texture = null;
        if (Find(relativePath) is { } original)
        {
            var pixels = new Color[original.Width * original.Height];
            original.GetData(pixels);
            // Photo textures are shrunk on screen, so they need much more averaging than paintings to stay free of speckle.
            var photo = relativePath.StartsWith("Textures/", StringComparison.Ordinal);
            Repaint(pixels, original.Width, original.Height, style,
                photo ? original.Width / 64 : style.Smoothing, photo ? 0.3f : 1f);
            texture = new Texture2D(_device, original.Width, original.Height);
            texture.SetData(pixels);
        }
        return _repainted[(style, relativePath)] = texture;
    }

    /// <summary>
    /// A model's triangles, unindexed, each painted one colour of a style: that of its flat texture, lit or
    /// shadowed by the way the triangle faces.
    /// </summary>
    public VertexBuffer Painted(Model3D model, RetroStyle style)
    {
        if (_painted.TryGetValue((style, model.Name), out var cached)) return cached;
        var (vertices, indices) = _meshes[model.Name];
        var pixels = new Color[model.Flat.Width * model.Flat.Height];
        model.Flat.GetData(pixels);
        var light = Vector3.Normalize(new(-0.35f, 0.85f, -0.4f));
        var painted = new VertexPositionColor[indices.Length];
        for (var i = 0; i + 2 < indices.Length; i += 3)
        {
            var (a, b, c) = (vertices[indices[i]], vertices[indices[i + 1]], vertices[indices[i + 2]]);
            var uv = (a.TextureCoordinate + b.TextureCoordinate + c.TextureCoordinate) / 3;
            var x = Math.Clamp((int)(uv.X * model.Flat.Width), 0, model.Flat.Width - 1);
            var y = Math.Clamp((int)(uv.Y * model.Flat.Height), 0, model.Flat.Height - 1);
            var colour = style.Shade(pixels[y * model.Flat.Width + x],
                Vector3.Dot(Vector3.Normalize(a.Normal + b.Normal + c.Normal), light));
            painted[i] = new(a.Position, colour);
            painted[i + 1] = new(b.Position, colour);
            painted[i + 2] = new(c.Position, colour);
        }
        var buffer = new VertexBuffer(_device, typeof(VertexPositionColor), painted.Length, BufferUsage.WriteOnly);
        buffer.SetData(painted);
        return _painted[(style, model.Name)] = buffer;
    }

    // Averaging each pixel with its neighbours first clears away fine grain and leaves flat areas with hard edges.
    private static void Repaint(Color[] pixels, int width, int height, RetroStyle style, int radius, float contrast)
    {
        var mean = new long[3];
        var opaque = 0;
        foreach (var p in pixels)
        {
            if (p.A < 128) continue;
            mean[0] += p.R;
            mean[1] += p.G;
            mean[2] += p.B;
            opaque++;
        }

        for (var c = 0; c < 3; c++) mean[c] /= Math.Max(1, opaque);

        // Sums of each channel over every rectangle from the top left, so any box can be averaged in four reads.
        var stride = width + 1;
        var sums = new long[stride * (height + 1) * 3];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        for (var c = 0; c < 3; c++)
        {
            var p = pixels[y * width + x];
            var value = c == 0 ? p.R : c == 1 ? p.G : p.B;
            sums[((y + 1) * stride + x + 1) * 3 + c] = value + sums[(y * stride + x + 1) * 3 + c]
                + sums[((y + 1) * stride + x) * 3 + c] - sums[(y * stride + x) * 3 + c];
        }

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (pixels[y * width + x].A < 128) continue;
            int x0 = Math.Max(0, x - radius), x1 = Math.Min(width, x + radius + 1);
            int y0 = Math.Max(0, y - radius), y1 = Math.Min(height, y + radius + 1);
            var count = (x1 - x0) * (y1 - y0);
            int Average(int c) => (int)((sums[(y1 * stride + x1) * 3 + c] - sums[(y0 * stride + x1) * 3 + c]
                - sums[(y1 * stride + x0) * 3 + c] + sums[(y0 * stride + x0) * 3 + c]) / count);

            int Soften(int c) => (int)(mean[c] + (Average(c) - mean[c]) * contrast);

            pixels[y * width + x] = style.Choose(Soften(0), Soften(1), Soften(2));
        }
    }

    private Model3D LoadModel(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (new string(reader.ReadChars(4)) != "NZM1") throw new InvalidDataException(path);
        var vertices = new VertexPositionNormalTexture[reader.ReadInt32()];
        for (var i = 0; i < vertices.Length; i++)
        {
            vertices[i] = new(
                new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                new(reader.ReadSingle(), reader.ReadSingle()));
        }
        var indices = new int[reader.ReadInt32()];
        for (var i = 0; i < indices.Length; i++) indices[i] = reader.ReadInt32();

        var vertexBuffer = new VertexBuffer(_device, typeof(VertexPositionNormalTexture), vertices.Length, BufferUsage.WriteOnly);
        vertexBuffer.SetData(vertices);
        var indexBuffer = new IndexBuffer(_device, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
        indexBuffer.SetData(indices);
        var name = Path.GetFileNameWithoutExtension(path);
        Texture2D Required(string file) => Find(Path.Combine("Models", file))
            ?? throw new FileNotFoundException("Model texture missing.", file);
        _meshes[name] = (vertices, indices);
        return new(name, vertexBuffer, indexBuffer, Required($"{name}.png"), Required($"{name}_flat.png"));
    }

    private Texture2D SoftDisc(int size, float falloff)
    {
        var data = new Color[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var d = Vector2.Distance(new(x + 0.5f, y + 0.5f), new(size / 2f)) / (size / 2f);
            var a = falloff == 0 ? (d <= 1 ? 1 : 0) : MathF.Pow(Math.Max(0, 1 - d), falloff);
            data[y * size + x] = new Color(a, a, a, a);
        }
        var texture = new Texture2D(_device, size, size);
        texture.SetData(data);
        return texture;
    }

    public void Dispose()
    {
        foreach (var model in _models.Values) { model.Vertices.Dispose(); model.Indices.Dispose(); }
        foreach (var buffer in _painted.Values) buffer.Dispose();
        foreach (var texture in _repainted.Values) texture?.Dispose();
        Disc.Dispose();
        foreach (var texture in _textures.Values) texture?.Dispose();
        White.Dispose();
        Glow.Dispose();
        Puff.Dispose();
    }
}
