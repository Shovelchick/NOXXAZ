using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Noxxaz.Rendering;

namespace Noxxaz.Screens;

/// <summary>
/// The logo painting, animated: stars and weapon fire pass behind the floating emblem, its lights pulse
/// and a gleam crosses the metal. The layers are cut from the painting by <c>tools/make_title_art.py</c>.
/// </summary>
public sealed class TitleScreen(Assets assets)
{
    private const int Width = 1920;

    /// <summary>The painting's height on the canvas; the menu goes below it.</summary>
    public const int ArtHeight = 818;

    private static readonly Vector2 Centre = new(Width / 2f, ArtHeight / 2f);

    /// <summary>Where the two Xs of the logo cross.</summary>
    private static readonly Vector2[] Crossings = [new(880, 425), new(1040, 425)];

    /// <param name="style">The retro style to repaint the picture in, if any.</param>
    public void Draw(SpriteBatch batch, float time, RetroStyle? style)
    {
        var far = Zoom(Centre, 1.006f + 0.006f * MathF.Sin(time * 0.23f), Vector2.Zero);
        var near = Zoom(Centre, 1.012f + 0.006f * MathF.Sin(time * 0.9f),
            new(3 * MathF.Sin(time * 0.6f), 5 * MathF.Sin(time * 1.1f)));

        // CGA's four colours cannot hold a soft glow, so it has its own painting and swaps lit and unlit colours.
        var cga = style == RetroStyle.Cga;
        var pulse = 0.5f + 0.5f * MathF.Sin(time * 2.2f);

        Layer(batch, cga ? Picture("backdrop_cga", null) : Picture("backdrop", style), far, Color.White);
        if (!cga)
        {
            Layer(batch, Picture("engines", null), far, Light(0.3f + 0.45f * Flicker(time, 17)));
            Layer(batch, Picture("fire", null), far, Light(0.25f + 0.5f * Flicker(time * 0.8f, 41)));
        }
        Stars(batch, time, style);
        Bolts(batch, time, style);

        if (cga) Layer(batch, Picture(pulse > 0.7f ? "emblem_cga_lit" : "emblem_cga", null), near, Color.White);
        else
        {
            Layer(batch, Picture("emblem", style), near, Color.White);
            Layer(batch, Picture("glow_blue", null), near, Light(0.1f + 0.6f * pulse));
            Layer(batch, Picture("glow_orange", null), near, Light(0.1f + 0.7f * (1 - pulse)));
        }
        Gleam(batch, time, near);
        foreach (var at in Crossings) Flare(batch, near(at), time + at.X, style);
    }

    private Texture2D Picture(string name, RetroStyle? style)
    {
        var path = $"Title/{name}.png";
        return (style is null ? assets.Find(path) : assets.Repainted(path, style))
            ?? throw new FileNotFoundException("Title art missing.", path);
    }

    private static Func<Vector2, Vector2> Zoom(Vector2 about, float scale, Vector2 shift) =>
        point => about + (point - about) * scale + shift;

    /// <summary>A tint that adds to what is behind it, as the batch's colours are premultiplied.</summary>
    private static Color Light(float strength) => new(strength, strength, strength, 0f);

    private static Color Light(Color colour, float strength) => new(colour.ToVector4() * new Vector4(strength, strength, strength, 0));

    /// <summary>An uneven wavering between 0 and 1.</summary>
    private static float Flicker(float time, float seed) =>
        0.5f + 0.25f * MathF.Sin(time * 11 + seed) + 0.15f * MathF.Sin(time * 23 + seed * 3) + 0.1f * MathF.Sin(time * 47 + seed * 7);

    /// <summary>Draws a full-size or half-size layer of the painting.</summary>
    private static void Layer(SpriteBatch batch, Texture2D texture, Func<Vector2, Vector2> place, Color tint)
    {
        var corner = place(Vector2.Zero);
        var size = place(new(Width, ArtHeight)) - corner;
        batch.Draw(texture, corner, null, tint, 0, Vector2.Zero, size / new Vector2(texture.Width, texture.Height), SpriteEffects.None, 0);
    }

    /// <summary>A repeatable scatter: the fraction left over from a large multiple of the index.</summary>
    private static float Scatter(int index, float salt) => Math.Abs(MathF.Sin(index * 12.9898f + salt) * 43758.547f) % 1;

    private void Stars(SpriteBatch batch, float time, RetroStyle? style)
    {
        for (var i = 0; i < 150; i++)
        {
            // Nearer stars are bigger, brighter and faster.
            var depth = Scatter(i, 1);
            var x = Width - (Scatter(i, 2) * Width + time * (8 + 90 * depth * depth)) % Width;
            var y = Scatter(i, 3) * ArtHeight;
            var size = 1.5f + 3 * depth * depth;
            var twinkle = 0.65f + 0.35f * MathF.Sin(time * (2 + 3 * depth) + i);
            var colour = new Color(190, 225, 255);
            batch.Draw(assets.Disc, new Vector2(x, y), null,
                style?.Effect(colour) ?? Light(colour, twinkle * (0.3f + 0.7f * depth)),
                0, new(16), size / 32, SpriteEffects.None, 0);
        }
    }

    /// <summary>The pilot's wing fires up and to the right; the enemy fires back down and to the left.</summary>
    private void Bolts(SpriteBatch batch, float time, RetroStyle? style)
    {
        for (var i = 0; i < 10; i++)
        {
            var friendly = i % 2 == 0;
            var period = 1.6f + Scatter(i, 4) * 1.8f;
            var age = (time / period + Scatter(i, 5)) % 1;
            var shot = (int)(time / period + Scatter(i, 5));
            var spread = Scatter(i * 31 + shot, 6);
            var from = friendly ? new Vector2(180 + 260 * spread, 300 + 460 * Scatter(i, 7))
                : new Vector2(1560 + 240 * spread, 80 + 520 * Scatter(i, 7));
            var way = friendly ? Vector2.Normalize(new(1, -0.38f)) : Vector2.Normalize(new(-1, 0.45f));
            var at = from + way * (age * 650);
            var colour = friendly ? new Color(90, 220, 255) : new Color(255, 90, 110);
            var tint = style?.Effect(colour) ?? Light(colour, MathF.Sin(age * MathF.PI));
            var angle = MathF.Atan2(way.Y, way.X);
            var texture = style is null || style == RetroStyle.Vga ? assets.Glow : assets.Disc;
            var half = new Vector2(texture.Width / 2f);
            batch.Draw(texture, at, null, tint, angle, half, new Vector2(110, 11) / texture.Width, SpriteEffects.None, 0);
            if (style is null)
                batch.Draw(texture, at, null, Light(MathF.Sin(age * MathF.PI)), angle, half, new Vector2(55, 5) / texture.Width, SpriteEffects.None, 0);
        }
    }

    /// <summary>A slanted band of light that crosses the emblem's metal every few seconds.</summary>
    private void Gleam(SpriteBatch batch, float time, Func<Vector2, Vector2> place)
    {
        const float period = 4.5f, crossing = 1.3f, slant = 0.45f;
        const int strip = 6;
        var through = time % period / crossing;
        if (through > 1) return;
        var shine = Picture("shine", null);
        var middle = MathHelper.SmoothStep(150, 1770, through);
        var scale = place(Vector2.UnitX).X - place(Vector2.Zero).X;
        for (var y = 120; y < 700; y += strip)
        {
            var centre = middle + (ArtHeight / 2f - y) * slant;
            // Bands of four widths on top of each other give the gleam a soft edge.
            foreach (var width in (ReadOnlySpan<int>)[180, 120, 70, 24])
            {
                var source = new Rectangle((int)centre - width / 2, y, width, strip);
                batch.Draw(shine, place(new(source.X, source.Y)), source, Light(0.2f), 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            }
        }
    }

    private void Flare(SpriteBatch batch, Vector2 at, float time, RetroStyle? style)
    {
        if (style is not null) return;
        var strength = 0.25f + 0.35f * Flicker(time * 0.35f, 5);
        var colour = new Color(150, 225, 255);
        var half = new Vector2(assets.Glow.Width / 2f);
        void Spot(float wide, float high, float level) =>
            batch.Draw(assets.Glow, at, null, Light(colour, level), 0, half, new Vector2(wide, high) / assets.Glow.Width, SpriteEffects.None, 0);
        Spot(110, 110, strength);
        Spot(340, 14, strength);
        Spot(14, 230, strength * 0.8f);
    }
}
