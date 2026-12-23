using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Noxxaz.Rendering;

/// <summary>Camera-facing sprites for fire, sparks, smoke and exhaust.</summary>
public sealed class Particles
{
    private struct Particle
    {
        public Vector3 Position, Velocity;
        public Color Color;
        public float Life, Duration, Size, Growth, Gravity;
        public bool Smoke;
    }

    private const int Capacity = 2500;
    private readonly Particle[] _items = new Particle[Capacity];
    private readonly VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[Capacity * 6];
    private readonly Random _random = new(7);
    private int _next;

    private float Rand(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private Vector3 Scatter(float speed) =>
        Vector3.Normalize(new Vector3(Rand(-1, 1), Rand(-1, 1) + 0.01f, Rand(-1, 1))) * Rand(0.2f, 1) * speed;

    public void Add(Vector3 position, Vector3 velocity, Color color, float size, float life,
        float growth = 0, float gravity = 0, bool smoke = false)
    {
        _items[_next] = new()
        {
            Position = position, Velocity = velocity, Color = color, Size = size,
            Life = life, Duration = life, Growth = growth, Gravity = gravity, Smoke = smoke,
        };
        _next = (_next + 1) % Capacity;
    }

    public void Explode(Vector3 at, float size)
    {
        Add(at, default, new Color(255, 240, 200), 2.6f * size, 0.18f, 6 * size);
        for (var i = 0; i < 26 * size; i++)
            Add(at + Scatter(0.4f * size), Scatter(4 * size), new Color(255, _random.Next(90, 190), 40), Rand(0.35f, 0.9f) * size, Rand(0.25f, 0.65f), 0.8f);
        for (var i = 0; i < 18 * size; i++)
            Add(at, Scatter(13), new Color(255, 220, 130), 0.12f, Rand(0.3f, 0.9f), 0, 14);
        for (var i = 0; i < 9 * size; i++)
            Add(at + Scatter(0.5f * size), Scatter(1.5f) + Vector3.Up, new Color(45, 42, 48), Rand(0.6f, 1.2f) * size, Rand(0.8f, 1.6f), 1.2f, -0.5f, true);
    }

    public void Clear() => Array.Clear(_items);

    public void Update(float dt)
    {
        for (var i = 0; i < Capacity; i++)
        {
            ref var p = ref _items[i];
            if (p.Life <= 0) continue;
            p.Life -= dt;
            p.Velocity.Y -= p.Gravity * dt;
            p.Velocity *= 1 - 1.5f * dt;
            p.Position += p.Velocity * dt;
            p.Size += p.Growth * dt;
        }
    }

    public void Draw(GraphicsDevice device, BasicEffect effect, Assets assets, Vector3 right, Vector3 up, RetroStyle? style)
    {
        device.DepthStencilState = DepthStencilState.DepthRead;
        device.RasterizerState = RasterizerState.CullNone;
        device.SamplerStates[0] = style is null ? SamplerState.LinearClamp : SamplerState.PointClamp;
        Pass(true, BlendState.AlphaBlend, style is null ? assets.Puff : assets.Disc);
        Pass(false, style is null ? BlendState.Additive : BlendState.AlphaBlend, style is null ? assets.Glow : assets.Disc);

        void Pass(bool smoke, BlendState blend, Texture2D texture)
        {
            var n = 0;
            foreach (ref readonly var p in _items.AsSpan())
            {
                if (p.Life <= 0 || p.Smoke != smoke) continue;
                var color = p.Color * (Math.Min(1, p.Life / p.Duration * 1.6f) * (smoke ? 0.45f : 1));
                var size = p.Size;
                if (style is not null)
                {
                    // Solid dots that shrink away as they change colour.
                    var age = 1 - p.Life / p.Duration;
                    color = style.Particle(age, smoke);
                    size *= 0.6f * (1 - age * 0.7f);
                }
                var r = right * size / 2;
                var u = up * size / 2;
                var a = new VertexPositionColorTexture(p.Position - r + u, color, new(0, 0));
                var b = new VertexPositionColorTexture(p.Position + r + u, color, new(1, 0));
                var c = new VertexPositionColorTexture(p.Position + r - u, color, new(1, 1));
                var d = new VertexPositionColorTexture(p.Position - r - u, color, new(0, 1));
                _vertices[n++] = a; _vertices[n++] = b; _vertices[n++] = c;
                _vertices[n++] = a; _vertices[n++] = c; _vertices[n++] = d;
            }
            if (n == 0) return;
            device.BlendState = blend;
            effect.World = Matrix.Identity;
            effect.Texture = texture;
            effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, n / 3);
        }
    }
}
