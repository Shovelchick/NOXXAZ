using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Noxxaz.Core;
using Barrier = Noxxaz.Core.Barrier;
using N = System.Numerics;

namespace Noxxaz.Rendering;

/// <summary>Draws a <see cref="World"/> with an isometric orthographic camera.</summary>
public sealed class Scene : IDisposable
{
    private static readonly Vector3 CameraOffset = V(Core.View.CameraDirection) * 60;

    private static readonly DepthStencilState ShadowOnce = new()
    {
        DepthBufferWriteEnable = false,
        StencilEnable = true,
        StencilFunction = CompareFunction.Equal,
        ReferenceStencil = 0,
        StencilPass = StencilOperation.Increment,
    };

    private readonly GraphicsDevice _device;
    private readonly Assets _assets;
    private readonly BasicEffect _lit;
    private readonly BasicEffect _flat;
    private readonly BasicEffect _paint;
    private readonly VertexPositionNormalTexture[] _quad = new VertexPositionNormalTexture[6];
    private readonly (Vector3 Position, float Size, float Shade)[] _stars = new (Vector3, float, float)[260];
    private Theme _theme = Theme.For("dock");
    private Scheme _scheme = null!;
    private float _time;

    public Scene(GraphicsDevice device, Assets assets)
    {
        _device = device;
        _assets = assets;
        _lit = new BasicEffect(device) { TextureEnabled = true, LightingEnabled = true, PreferPerPixelLighting = true };
        _flat = new BasicEffect(device) { TextureEnabled = true, VertexColorEnabled = true };
        _paint = new BasicEffect(device) { VertexColorEnabled = true };
        var random = new Random(11);
        for (var i = 0; i < _stars.Length; i++)
        {
            _stars[i] = (new((float)random.NextDouble() * 90 - 45, -4 - (float)random.NextDouble() * 25, (float)random.NextDouble() * 120),
                0.08f + (float)random.NextDouble() * 0.22f, 0.35f + (float)random.NextDouble() * 0.65f);
        }
    }

    public Particles Particles { get; } = new();
    public float Shake { get; set; }
    public bool ShakeEnabled { get; set; } = true;

    /// <summary>Draws for a period adapter's palette instead; see <see cref="RetroStyle"/>.</summary>
    public RetroStyle? Style { get; set; }

    /// <summary>Plain colours instead of the photo textures.</summary>
    public bool Flat { get; set; }

    private Texture2D? Photo(string stem) => Style switch
    {
        null => Flat ? null : _assets.Find($"Textures/{stem}.jpg"),
        { Textured: true } style => _assets.Repainted($"Textures/{stem}.jpg", style),
        _ => null,
    };

    private static Vector3 V(N.Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>Draw dotted sight line from the nose to the edge of the screen.</summary>
    public bool AimLine { get; set; }

    public void Draw(World world, float time)
    {
        _theme = Theme.For(world.Stage.Theme);
        _time = time;
        if (Style is not null)
        {
            _scheme = Style.For(_theme, world.Stage.Theme);
            _theme = _theme with { Sky = _scheme.Sky, Trim = _scheme.Trim };
        }
        _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, _theme.Sky, 1, 0);

        var focus = V(Core.View.Focus(world.Player));
        if (ShakeEnabled && Shake > 0) focus += new Vector3(MathF.Sin(time * 71), MathF.Sin(time * 93), 0) * Shake * 0.5f;
        var view = Matrix.CreateLookAt(focus + CameraOffset, focus, Vector3.Up);
        var projection = Matrix.CreateOrthographic(Core.View.Width, Core.View.Height, 1, 140);
        var inverse = Matrix.Invert(view);

        foreach (var effect in new[] { _lit, _flat, _paint })
        {
            effect.View = view;
            effect.Projection = projection;
        }
        _lit.AmbientLightColor = new Vector3(0.48f);
        _lit.DirectionalLight0.Enabled = true;
        _lit.DirectionalLight0.Direction = Vector3.Normalize(new(0.35f, -0.85f, 0.4f));
        _lit.DirectionalLight0.DiffuseColor = _theme.Sun * 0.75f;
        _lit.DirectionalLight0.SpecularColor = new Vector3(Style is null ? 0.35f : 0);
        _lit.DirectionalLight1.Enabled = true;
        _lit.DirectionalLight1.Direction = Vector3.Normalize(new(-0.6f, -0.2f, -0.3f));
        _lit.DirectionalLight1.DiffuseColor = _theme.Trim.ToVector3() * 0.3f;
        _lit.SpecularPower = 24;

        DrawBackdrop(world);
        DrawGround(world);
        DrawBarriers(world, time, opaque: true);
        DrawShadows(world);
        DrawActors(world, time);
        DrawBarriers(world, time, opaque: false);
        DrawEffects(world, time);
        Particles.Draw(_device, _flat, _assets, inverse.Right, inverse.Up, Style);
    }

    private void DrawBackdrop(World world)
    {
        if (world.Stage.Walled) return;
        foreach (var (position, size, shade) in _stars)
        {
            // Deeper stars scroll more slowly, which gives the void some depth.
            var factor = 1 + position.Y / 40;
            var z = world.Player.Z - 25 + Mod(position.Z - world.Player.Z * factor, 120);
            Billboard(new(position.X, position.Y, z), size, Color.White * shade, BlendState.Additive);
        }
        var rock = _assets.Model("rock");
        for (var i = (int)(world.Player.Z / 9) - 3; i < (int)(world.Player.Z / 9) + 8; i++)
        {
            var side = (i & 1) == 0 ? 1 : -1;
            var seed = i * 37 % 11;
            var at = new Vector3(side * (11.5f + seed * 0.5f), -3 + seed * 0.4f, i * 9 + seed * 0.3f);
            Draw(rock, Matrix.CreateScale(1.2f + seed * 0.2f) * Matrix.CreateRotationY(i + seed) * Matrix.CreateTranslation(at), new(0.7f, 0.62f, 0.8f));
        }
    }

    private static float Mod(float value, float size) => (value % size + size) % size;

    private void DrawGround(World world)
    {
        var start = (int)MathF.Floor(world.Player.Z / 8) * 8 - 24;
        if (Style is not null && world.Stage.Walled)
        {
            DrawDeck(start);
            return;
        }
        if (!world.Stage.Walled)
        {
            // A faint reference grid keeps altitude readable without a floor.
            for (var z = start; z < start + 80; z += 4)
                Cube(new(0, -0.05f, z), new(18, 0.02f, 0.07f), Style is null ? _theme.FloorTint : _scheme.Edge, null);
            for (var x = -8; x <= 8; x += 4)
                Cube(new(x, -0.05f, world.Player.Z + 14), new(0.05f, 0.02f, 76), Style is null ? _theme.FloorTint : _scheme.Edge, null);
            return;
        }

        var floor = _theme.Floor is { } stem ? Photo(stem) : null;
        for (var z = start; z < start + 80; z += 8)
        {
            for (var x = -24; x < 24; x += 8)
            {
                var alternate = ((x + z) / 8 & 1) == 0 ? 1f : 0.88f;
                Quad(new(x, 0, z), new(x, 0, z + 8), new(x + 8, 0, z + 8), new(x + 8, 0, z), Vector3.Up,
                    floor, _theme.FloorTint.ToVector3() * alternate, 2);
            }
            // Deck seams and edge lights give a sense of speed.
            Cube(new(0, 0.01f, z), new(18, 0.02f, 0.14f), Color.Lerp(_theme.FloorTint, Color.Black, 0.55f), null);
            foreach (var side in new[] { -9f, 9f })
                Cube(new(side, 0.05f, z + 4), new(0.25f, 0.1f, 2.2f), _theme.Trim, null, emissive: true);
        }

        var wall = Photo(_theme.Wall);
        for (var z = start; z < start + 80; z += 4)
        {
            var height = 1.6f + (z * 7 % 5 + 5) % 5 * 0.35f;
            Cube(new(11.2f, height / 2, z + 2), new(3, height, 3.85f), _theme.WallTint, wall);
            Cube(new(-10.6f, 0.3f, z + 2), new(1.6f, 0.6f, 3.85f), _theme.WallTint, wall);
        }
    }

    /// <summary>The retro floor: bevelled plates with a rivet in each corner, and solid blocks for side walls.</summary>
    private void DrawDeck(int start)
    {
        void Paint(float x0, float x1, float z0, float z1, float y, Color colour) =>
            Quad(new(x0, y, z0), new(x0, y, z1), new(x1, y, z1), new(x1, y, z0), Vector3.Up, null, colour.ToVector3(), 1, emissive: true);

        var floor = _theme.Floor is { } stem ? Photo(stem) : null;
        var wall = Photo(_theme.Wall);
        for (var z = start; z < start + 80; z += 4)
        {
            // The side walls hide whatever the plates would show beyond them.
            for (var x = -20; x < 20; x += 4)
            {
                Quad(new(x, 0, z), new(x, 0, z + 4), new(x + 4, 0, z + 4), new(x + 4, 0, z), Vector3.Up,
                    floor, _scheme.Floor.ToVector3(), 1, emissive: true);
                Paint(x, x + 4, z, z + 0.09f, 0.004f, _scheme.Edge);
                Paint(x, x + 0.09f, z, z + 4, 0.004f, _scheme.Edge);
                Paint(x, x + 4, z + 3.88f, z + 4, 0.006f, _scheme.Seam);
                Paint(x + 3.88f, x + 4, z, z + 4, 0.006f, _scheme.Seam);
                foreach (var dx in (float[])[0.4f, 3.35f])
                foreach (var dz in (float[])[0.4f, 3.35f])
                    Paint(x + dx, x + dx + 0.18f, z + dz, z + dz + 0.18f, 0.008f, _scheme.Edge);
            }

            if ((z & 7) == 0)
                foreach (var side in new[] { -9f, 9f })
                    Cube(new(side, 0.05f, z + 4), new(0.25f, 0.1f, 2.2f), _scheme.Trim, null, emissive: true);
            var height = 1.6f + (z * 7 % 5 + 5) % 5 * 0.35f;
            Cube(new(11.2f, height / 2, z + 2), new(3, height, 3.85f), _theme.WallTint, wall, faces: _scheme.Wall);
            Cube(new(11.2f, height + 0.02f, z + 2), new(1.8f, 0.04f, 2.4f), _scheme.Wall.Front, null, emissive: true);
            Cube(new(-10.6f, 0.3f, z + 2), new(1.6f, 0.6f, 3.85f), _theme.WallTint, wall, faces: _scheme.Wall);
        }
    }

    private void DrawBarriers(World world, float time, bool opaque)
    {
        var lattice = !world.Stage.Walled;
        if (opaque == lattice) return;
        var texture = Photo(_theme.Wall);
        foreach (var barrier in world.Stage.Barriers)
        {
            var ahead = barrier.Z - world.Player.Z;
            if (ahead is < -14 or > 40) continue;

            const float edge = World.HalfWidth + 1.2f;
            var left = barrier.GapX - barrier.GapWidth / 2;
            var right = barrier.GapX + barrier.GapWidth / 2;
            // Walls already passed fade so that they never hide the ship.
            var alpha = ahead < -1 ? 0.25f : 1f;
            // Nothing is see-through in the retro styles, so a wall behind the ship keeps only its lit top edge.
            var gone = Style is not null && ahead < -1;
            Slab(-edge, left, 0, Barrier.Height);
            Slab(right, edge, 0, Barrier.Height);
            Slab(left, right, 0, barrier.GapBottom);
            Slab(left, right, barrier.GapTop, Barrier.Height);

            void Slab(float x0, float x1, float y0, float y1)
            {
                x0 = MathF.Max(x0, -edge);
                x1 = MathF.Min(x1, edge);
                if (x1 - x0 < 0.05f || y1 - y0 < 0.05f) return;
                var centre = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, barrier.Z);
                var size = new Vector3(x1 - x0, y1 - y0, Barrier.Thickness);
                if (lattice)
                {
                    for (var y = y0 + 0.3f; y < y1; y += 0.7f)
                        Cube(new(centre.X, y, barrier.Z), new(size.X, 0.09f, 0.09f), Style is not null ? (MathF.Sin(time * 9 + y * 3) > 0 ? _scheme.Barrier.Top : _scheme.Barrier.Side)
                                : _theme.Trim * (0.55f + 0.45f * MathF.Sin(time * 9 + y * 3)), null, emissive: true,
                            blend: Style is null ? BlendState.Additive : null);
                    return;
                }
                if (!gone) Cube(centre, size, _theme.WallTint, texture, alpha: alpha, faces: Style is null ? null : _scheme.Barrier);
                Cube(new(centre.X, y1 + 0.06f, barrier.Z), new(size.X, 0.14f, Barrier.Thickness + 0.1f), _theme.Trim, null, emissive: true, alpha: Style is null ? alpha : 1);
            }
        }
    }

    private void DrawShadows(World world)
    {
        var flatten = Matrix.CreateScale(1, 0.001f, 1) * Matrix.CreateTranslation(0, 0.04f, 0);
        _device.DepthStencilState = ShadowOnce;
        _device.BlendState = BlendState.AlphaBlend;
        foreach (var (model, transform) in Actors(world, 0))
        {
            var shadow = transform;
            var at = transform.Translation;
            var matrix = shadow * Matrix.CreateTranslation(-at.X, -at.Y, -at.Z) * flatten * Matrix.CreateTranslation(at.X, 0, at.Z);
            Draw(model, matrix, Vector3.Zero, alpha: Style is null ? 0.5f : 1, keepStates: true, lit: false);
        }
    }

    private IEnumerable<(Model3D, Matrix)> Actors(World world, float time)
    {
        if (world.Alive)
        {
            yield return (_assets.Model(world.Ship.Model),
                Matrix.CreateRotationZ(world.Bank * 0.55f) * Matrix.CreateRotationX(-world.Pitch * 0.22f)
                * Matrix.CreateRotationY(-world.Bank * 0.12f) * Matrix.CreateTranslation(V(world.Player)));
        }

        foreach (var enemy in world.Enemies)
        {
            var name = enemy.Kind switch
            {
                EnemyKind.Turret => "turret",
                EnemyKind.Rocket => "rocket",
                EnemyKind.Drone => "drone",
                EnemyKind.Fighter => "fighter",
                EnemyKind.FuelTank => "fueltank",
                EnemyKind.Mine => "mine",
                _ => "dish",
            };
            var rotation = enemy.Kind switch
            {
                // Turrets swivel to follow the ship.
                EnemyKind.Turret => Matrix.CreateRotationY(MathF.Atan2(world.Player.X - enemy.Position.X, world.Player.Z - enemy.Position.Z)),
                EnemyKind.Drone => Matrix.CreateRotationY(MathF.PI + MathF.Sin(enemy.Age * 3) * 0.6f),
                EnemyKind.Fighter => Matrix.CreateRotationZ(-enemy.Velocity.X * 0.3f) * Matrix.CreateRotationY(MathF.PI),
                EnemyKind.Mine => Matrix.CreateRotationX(enemy.Age) * Matrix.CreateRotationY(enemy.Age * 1.7f),
                EnemyKind.Dish => Matrix.CreateRotationY(MathF.PI + MathF.Sin(enemy.Age) * 0.8f),
                _ => Matrix.Identity,
            };
            yield return (_assets.Model(name), rotation * Matrix.CreateTranslation(V(enemy.Position)));
        }

        if (world.Boss is { } boss)
        {
            var sway = Matrix.CreateRotationZ(MathF.Sin(boss.Age * 1.3f) * 0.12f) * Matrix.CreateRotationY(MathF.Sin(boss.Age * 0.7f) * 0.2f);
            yield return (_assets.Model(boss.Data.Model), sway * Matrix.CreateTranslation(V(boss.Position)));
        }
    }

    private void DrawActors(World world, float time)
    {
        var blink = world.Invulnerable > 0 && world.Invulnerable < 5 && (int)(time * 12) % 2 == 0;
        var first = true;
        foreach (var (model, transform) in Actors(world, time))
        {
            var isPlayer = first && world.Alive;
            first = false;
            if (isPlayer && blink) continue;
            var emissive = world.Boss is { HitFlash: > 0 } boss && model == _assets.Model(boss.Data.Model) ? 0.8f : 0;
            if (Style is not null) Outline(model, transform);
            Draw(model, transform, Vector3.One, emissive: emissive);
        }
    }

    /// <summary>A black silhouette nudged three pixels each way, which rims the model drawn over it.</summary>
    private void Outline(Model3D model, Matrix transform)
    {
        var camera = Matrix.Invert(_paint.View);
        var step = Core.View.Width / 1920 * 3;
        foreach (var nudge in new[] { camera.Right, camera.Left, camera.Up, camera.Down })
        {
            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            Draw(model, transform * Matrix.CreateTranslation(nudge * step), Vector3.Zero, keepStates: true, outline: true);
        }
    }

    private void DrawEffects(World world, float time)
    {
        foreach (var shot in world.Shots)
        {
            var color = shot.Hostile ? new Color(255, 60, 110) : new Color(90, 230, 255);
            var at = V(shot.Position);
            var back = Vector3.Normalize(V(shot.Velocity)) * 0.35f;
            for (var i = 0; i < 4; i++)
                Billboard(at - back * i, shot.Hostile ? 0.75f - i * 0.12f : 0.6f - i * 0.1f, color * (1 - i * 0.22f), BlendState.Additive);
            Billboard(at, 0.25f, Color.White, BlendState.Additive);
        }

        foreach (var missile in world.Missiles)
        {
            var at = V(missile.Position);
            var back = Vector3.Normalize(V(missile.Velocity)) * 0.28f;
            for (var i = 0; i < 5; i++)
                Billboard(at - back * i, 0.8f - i * 0.12f, new Color(255, 170, 70) * (1 - i * 0.18f), BlendState.Additive);
            Billboard(at, 0.45f, Color.White, BlendState.Additive);
        }

        if (world.Bomb is { } bomb)
        {
            var at = V(bomb.Position);
            Billboard(at, 1.3f, new Color(255, 90, 60) * (0.6f + 0.4f * MathF.Sin(time * 30)), BlendState.Additive);
            Cube(at, new(0.45f, 0.45f, 0.7f), new Color(60, 64, 78), null);
            Billboard(at, 0.35f, Color.White, BlendState.Additive);
        }

        if (!world.Alive) return;

        // Altitude guide: a dotted plumb line from the ship to its shadow.
        for (var y = 0.15f; y < world.Player.Y - 0.3f; y += DotSpacing)
            Billboard(new(world.Player.X, y, world.Player.Z), DotSize, _theme.Trim * 0.8f, BlendState.Additive);
        // Sight: two marks ahead at the ship's altitude show where shots will go.
        // The full aim line replaces them.
        foreach (var d in AimLine ? [] : new[] { 7f, 12f })
            Billboard(V(world.Player) + new Vector3(0, 0, d), 0.28f, new Color(120, 255, 190) * 0.6f, BlendState.Additive);

        if (AimLine) DrawAimLine(world);

        var (spread, tail, flame) = world.Ship.Model switch
        {
            "swift" => (0.2f, -1.1f, new Color(70, 240, 220)),
            "condor" => (0.62f, -1.15f, new Color(230, 240, 80)),
            _ => (0.42f, -1.05f, new Color(255, 150, 60)),
        };
        foreach (var x in new[] { -spread, spread })
            Billboard(V(world.Player) + new Vector3(x, -0.04f, tail), 0.55f + 0.12f * MathF.Sin(time * 50 + x * 9), flame, BlendState.Additive);
    }

    private const float DotSize = 0.14f, DotSpacing = 0.45f;

    /// <summary>The same dots as the plumb line, from the nose onwards; red when the course ends in a crash.</summary>
    private void DrawAimLine(World world)
    {
        var first = world.Player + new N.Vector3(0, 0, world.Ship.Nose + 0.2f);
        var end = first;
        while (Core.View.Contains(end, world.Player)) end.Z += DotSpacing;

        var danger = world.CollisionAhead(end.Z - world.Player.Z);
        // Red is painted rather than added, or it would wash out to white over the pale floors.
        var color = danger ? new Color(255, 30, 30) : _theme.Trim * 0.8f;
        var blend = danger ? BlendState.AlphaBlend : BlendState.Additive;
        var size = DotSize;
        if (danger && Style == RetroStyle.Cga)
        {
            // CGA has no red, so the warning is shown by bigger dots that flash.
            color = (int)(_time * 8) % 2 == 0 ? CgaStyle.Magenta : CgaStyle.White;
            size *= 2.2f;
        }
        for (var dot = first; dot.Z < end.Z; dot.Z += DotSpacing)
        {
            // A painted dot this small is faint in a single pass, so the warning is laid on three times.
            for (var pass = danger ? 3 : 1; pass > 0; pass--)
                Billboard(V(dot), size, color, blend);
        }
    }

    /// <summary>The ships side by side for the selection screen, left to right.</summary>
    public void DrawShowcase(IReadOnlyList<ShipSpec> ships, int selected, float time)
    {
        _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, new Color(6, 10, 22), 1, 0);
        var view = Matrix.CreateLookAt(new Vector3(0, 7, -8), Vector3.Zero, Vector3.Up);
        var up = Matrix.Invert(view).Up;
        _lit.View = _paint.View = view;
        _lit.Projection = _paint.Projection = Matrix.CreateOrthographic(16, 9, 1, 40);
        _lit.AmbientLightColor = new Vector3(0.55f);
        _lit.DirectionalLight0.Enabled = true;
        _lit.DirectionalLight0.Direction = Vector3.Normalize(new(0.35f, -0.85f, 0.4f));
        _lit.DirectionalLight0.DiffuseColor = new Vector3(0.75f);
        _lit.DirectionalLight1.Enabled = false;
        for (var i = 0; i < ships.Count; i++)
        {
            var spin = i == selected ? time * 1.2f : MathF.PI * 0.8f;
            var at = new Vector3((1 - i) * 5f, 0, 0) + up * 1.25f;
            Draw(_assets.Model(ships[i].Model),
                Matrix.CreateRotationY(spin) * Matrix.CreateScale(i == selected ? 1.9f : 1.4f) * Matrix.CreateTranslation(at),
                Vector3.One * (i == selected ? 1f : 0.6f));
        }
    }

    public void EmitTrails(World world)
    {
        foreach (var missile in world.Missiles)
            Particles.Add(V(missile.Position), Vector3.Zero, new(150, 150, 165), 0.35f, 0.4f, 1, smoke: true);
        foreach (var enemy in world.Enemies)
        {
            if (enemy is { Kind: EnemyKind.Rocket, Launched: true })
                Particles.Add(V(enemy.Position) - new Vector3(0, 0.9f, 0), new(0, -1, 0), new(255, 150, 60), 0.7f, 0.25f, -1);
        }
        if (world.Boss is { } boss && boss.Health < boss.Data.Health / 2)
            Particles.Add(V(boss.Position), new(0, 1.5f, -2), new(60, 50, 56), 1, 0.9f, 1.5f, smoke: true);
    }

    private void Billboard(Vector3 at, float size, Color color, BlendState blend)
    {
        var inverse = Matrix.Invert(_flat.View);
        var r = inverse.Right * size / 2;
        var u = inverse.Up * size / 2;
        Span<VertexPositionColorTexture> v =
        [
            new(at - r + u, color, new(0, 0)), new(at + r + u, color, new(1, 0)), new(at + r - u, color, new(1, 1)),
            new(at - r + u, color, new(0, 0)), new(at + r - u, color, new(1, 1)), new(at - r - u, color, new(0, 1)),
        ];
        if (Style is not null)
        {
            // Solid dots, a little smaller than the glow they replace.
            var solid = Style.Effect(color);
            for (var i = 0; i < v.Length; i++)
            {
                v[i].Color = solid;
                v[i].Position = at + (v[i].Position - at) * 0.7f;
            }
            blend = BlendState.AlphaBlend;
        }
        _device.BlendState = blend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.SamplerStates[0] = Style is null ? SamplerState.LinearClamp : SamplerState.PointClamp;
        _flat.World = Matrix.Identity;
        _flat.Texture = Style is null ? _assets.Glow : _assets.Disc;
        _flat.CurrentTechnique.Passes[0].Apply();
        v.CopyTo(_billboard);
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _billboard, 0, 2);
    }

    private readonly VertexPositionColorTexture[] _billboard = new VertexPositionColorTexture[6];

    private void Draw(Model3D model, Matrix world, Vector3 tint, float alpha = 1, float emissive = 0, bool keepStates = false, bool lit = true,
        bool outline = false)
    {
        if (!keepStates)
        {
            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.Default;
        }
        _device.RasterizerState = RasterizerState.CullClockwise;
        _device.SamplerStates[0] = SamplerState.AnisotropicClamp;
        if (Style is not null)
        {
            // Outlines are black and shadows the scheme's colour; a hit boss saturates.
            var silhouette = outline || !lit;
            _paint.World = world;
            _paint.VertexColorEnabled = !silhouette;
            _paint.DiffuseColor = outline ? Vector3.Zero : silhouette ? _scheme.Shadow.ToVector3()
                : emissive > 0 ? new Vector3(8) : Vector3.One;
            _paint.Alpha = alpha;
            _paint.CurrentTechnique.Passes[0].Apply();
            var painted = _assets.Painted(model, Style);
            _device.SetVertexBuffer(painted);
            _device.DrawPrimitives(PrimitiveType.TriangleList, 0, painted.VertexCount / 3);
            return;
        }
        _lit.World = world;
        _lit.LightingEnabled = lit;
        _lit.Texture = Flat ? model.Flat : model.Textured;
        _lit.DiffuseColor = tint;
        _lit.EmissiveColor = new Vector3(emissive);
        _lit.Alpha = alpha;
        _lit.CurrentTechnique.Passes[0].Apply();
        _device.SetVertexBuffer(model.Vertices);
        _device.Indices = model.Indices;
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, model.Indices.IndexCount / 3);
        _lit.LightingEnabled = true;
    }

    private void Cube(Vector3 centre, Vector3 size, Color color, Texture2D? texture, bool emissive = false, float alpha = 1,
        BlendState? blend = null, Faces? faces = null)
    {
        if (Style is not null)
        {
            var solid = Style.Effect(color);
            faces ??= new(solid, solid, solid);
            emissive = true;
        }
        var h = size / 2;
        var tint = color.ToVector3();
        var opacity = color.A / 255f * alpha;
        // Only the faces the camera can see: top, the near side (-X) and the back (-Z).
        Face(new(-h.X, h.Y, -h.Z), new(-h.X, h.Y, h.Z), new(h.X, h.Y, h.Z), new(h.X, h.Y, -h.Z), Vector3.Up, size.X, size.Z, faces?.Top);
        Face(new(-h.X, -h.Y, h.Z), new(-h.X, h.Y, h.Z), new(-h.X, h.Y, -h.Z), new(-h.X, -h.Y, -h.Z), Vector3.Left, size.Z, size.Y, faces?.Side);
        Face(new(-h.X, -h.Y, -h.Z), new(-h.X, h.Y, -h.Z), new(h.X, h.Y, -h.Z), new(h.X, -h.Y, -h.Z), Vector3.Forward, size.X, size.Y, faces?.Front);

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float u, float v, Color? face) =>
            Quad(centre + a, centre + b, centre + c, centre + d, normal, texture, face?.ToVector3() ?? tint,
                Math.Max(u, v) / 3, emissive, opacity, blend);
    }

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Texture2D? texture, Vector3 tint,
        float repeat, bool emissive = false, float alpha = 1, BlendState? blend = null)
    {
        _quad[0] = new(a, normal, new(0, 0));
        _quad[1] = new(b, normal, new(0, repeat));
        _quad[2] = new(c, normal, new(repeat, repeat));
        _quad[3] = _quad[0];
        _quad[4] = _quad[2];
        _quad[5] = new(d, normal, new(repeat, 0));

        _device.BlendState = blend ?? BlendState.AlphaBlend;
        _device.DepthStencilState = alpha < 1 || blend is not null ? DepthStencilState.DepthRead : DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.SamplerStates[0] = SamplerState.AnisotropicWrap;
        _lit.World = Matrix.Identity;
        _lit.LightingEnabled = !emissive;
        _lit.Texture = texture ?? _assets.White;
        // Photo textures average well below white, so lift them to keep the theme's brightness.
        _lit.DiffuseColor = texture is null ? tint : tint * 1.3f;
        _lit.EmissiveColor = Vector3.Zero;
        _lit.Alpha = alpha;
        _lit.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _quad, 0, 2);
        _lit.LightingEnabled = true;
    }

    public void Dispose()
    {
        _lit.Dispose();
        _flat.Dispose();
        _paint.Dispose();
    }
}
