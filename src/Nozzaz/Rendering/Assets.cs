using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Nozzaz.Rendering;

public sealed record Model3D(VertexBuffer Vertices, IndexBuffer Indices, Texture2D Textured, Texture2D Flat);

/// <summary>Loads the baked models, textures and images straight from the Content folder.</summary>
public sealed class Assets : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly Dictionary<string, Texture2D?> _textures = [];
    private readonly Dictionary<string, Model3D> _models = [];

    public Assets(GraphicsDevice device, string root)
    {
        _device = device;
        Root = root;
        White = new Texture2D(device, 1, 1);
        White.SetData([Color.White]);
        Glow = SoftDisc(64, 2.2f);
        Puff = SoftDisc(64, 1.1f);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(root, "Models"), "*.nzm"))
            _models[Path.GetFileNameWithoutExtension(path)] = LoadModel(path);
    }

    public string Root { get; }
    public Texture2D White { get; }
    public Texture2D Glow { get; }
    public Texture2D Puff { get; }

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
        return new(vertexBuffer, indexBuffer, Required($"{name}.png"), Required($"{name}_flat.png"));
    }

    private Texture2D SoftDisc(int size, float falloff)
    {
        var data = new Color[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var d = Vector2.Distance(new(x + 0.5f, y + 0.5f), new(size / 2f)) / (size / 2f);
            var a = MathF.Pow(Math.Max(0, 1 - d), falloff);
            data[y * size + x] = new Color(a, a, a, a);
        }
        var texture = new Texture2D(_device, size, size);
        texture.SetData(data);
        return texture;
    }

    public void Dispose()
    {
        foreach (var model in _models.Values) { model.Vertices.Dispose(); model.Indices.Dispose(); }
        foreach (var texture in _textures.Values) texture?.Dispose();
        White.Dispose();
        Glow.Dispose();
        Puff.Dispose();
    }
}
