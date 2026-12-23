using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Noxxaz.Core;
using Noxxaz.Rendering;
using Barrier = Noxxaz.Core.Barrier;

namespace Noxxaz.Screens;

/// <summary>In-flight instruments, laid out on the 1920×1080 canvas.</summary>
public sealed class Hud(Assets assets, Font font)
{
    /// <summary>The retro style being drawn, if any.</summary>
    public RetroStyle? Style { get; set; }

    public void Fill(SpriteBatch batch, float x, float y, float w, float h, Color color) =>
        batch.Draw(assets.White, new Rectangle((int)x, (int)y, (int)w, (int)h), Style?.Panel(color) ?? color);

    /// <summary>Whoever is speaking: their portrait beside their name and the line.</summary>
    /// <param name="shown">How many characters of the line to reveal; the panel is sized for all of them.</param>
    public void Radio(SpriteBatch batch, string speaker, string text, Vector2 at, int width, int portrait,
        float size, Color accent, int shown = int.MaxValue)
    {
        const int pad = 12, gap = 18;
        var textX = at.X + pad + portrait + gap;
        var lines = font.Wrap(text, size, width - portrait - 2 * pad - gap);
        var lineHeight = size * 1.35f;
        var height = (int)MathF.Max(portrait + 2 * pad, pad + size * 1.8f + lines.Count * lineHeight + pad);

        Fill(batch, at.X, at.Y, width, height, Color.Black * 0.72f);
        Fill(batch, at.X, at.Y, width, 3, accent);
        var file = $"Portraits/{speaker.ToLowerInvariant()}.png";
        if ((Style is null ? assets.Find(file) : assets.Repainted(file, Style)) is { } face)
            batch.Draw(face, new Rectangle((int)at.X + pad, (int)at.Y + pad, portrait, portrait), Color.White);

        font.Draw(batch, speaker, new(textX, at.Y + pad), size * 1.15f, accent);
        var y = at.Y + pad + size * 1.8f;
        foreach (var line in lines)
        {
            if (shown <= 0) break;
            font.Draw(batch, line[..Math.Min(line.Length, shown)], new(textX, y), size, Color.White);
            shown -= line.Length + 1;
            y += lineHeight;
        }
    }

    public void Draw(SpriteBatch batch, World world, int highScore, float time, bool controller)
    {
        var cyan = new Color(120, 230, 255);
        font.Draw(batch, "SCORE", new(48, 32), 24, cyan);
        font.Draw(batch, $"{world.Score:D7}", new(48, 64), 46, Color.White);
        font.Draw(batch, $"HI {Math.Max(highScore, world.Score):D7}", new(960, 32), 28, cyan, 0.5f);
        font.Draw(batch, $"STAGE {world.Stage.Number}  {world.Stage.Title}", new(1872, 32), 26, cyan, 1);

        var progress = Math.Clamp(world.Player.Z / world.Stage.Length, 0, 1);
        Fill(batch, 1572, 76, 300, 6, Color.White * 0.15f);
        Fill(batch, 1572, 76, 300 * progress, 6, cyan);

        font.Draw(batch, "FUEL", new(48, 982), 28, cyan);
        var low = world.Fuel < 25;
        var fuel = low ? (time % 0.4f < 0.2f ? Color.Red : Color.Orange) : new Color(255, 190, 60);
        // One pip per four units, so a bigger tank draws a longer gauge.
        var pips = (int)MathF.Ceiling(world.Ship.MaxFuel / 4);
        Fill(batch, 180, 984, pips * 16 + 4, 36, Color.Black * 0.6f);
        for (var i = 0; i < pips; i++)
            Fill(batch, 184 + i * 16, 988, 12, 28, world.Fuel > i * 4 ? fuel : Color.White * 0.08f);

        font.Draw(batch, "SHIELD", new(750, 982), 28, cyan);
        Fill(batch, 916, 984, world.Ship.Shields * 40 - 2, 36, Color.Black * 0.6f);
        for (var i = 0; i < world.Ship.Shields; i++)
            Fill(batch, 920 + i * 40, 988, 30, 28, i < world.Shields ? cyan : Color.White * 0.12f);

        font.Draw(batch, $"SHIPS x{Math.Max(0, world.Lives)}", new(1224, 982), 28, cyan);

        Weapon(1450, controller ? "B  MISSILE" : "M  MISSILE", world.MissileCooldown, world.Ship.MissileCooldown);
        Weapon(1660, controller ? "Y  BOMB" : "B  BOMB", world.BombCooldown, world.Ship.BombCooldown);

        void Weapon(float left, string label, float remaining, float cooldown)
        {
            var ready = remaining <= 0;
            var green = new Color(60, 255, 130);
            font.Draw(batch, label, new(left, 960), 22, ready ? green : Color.Gray);
            Fill(batch, left, 996, 180, 20, Color.Black * 0.6f);
            Fill(batch, left, 996, 180 * (1 - remaining / cooldown), 20, ready ? green : cyan * 0.45f);
            font.Draw(batch, ready ? "READY" : $"{MathF.Ceiling(remaining):0}s", new(left + 90, 1026), 18, Color.White, 0.5f);
        }

        // Altimeter, with the next opening marked in green.
        const float x = 1820, top = 380, height = 460;
        float Y(float altitude) => top + height * (1 - altitude / Barrier.Height);
        Fill(batch, x, top, 26, height, Color.Black * 0.55f);
        var next = world.Stage.Barriers.FirstOrDefault(b => b.Z > world.Player.Z - 1);
        if (next is not null && next.Z - world.Player.Z < 24)
        {
            var gapTop = Math.Min(next.GapTop, Barrier.Height);
            Fill(batch, x, Y(gapTop), 26, Y(next.GapBottom) - Y(gapTop), new Color(60, 255, 130) * 0.55f);
        }
        Fill(batch, x - 12, Y(world.Player.Y) - 4, 50, 8, Color.White);
        font.Draw(batch, "ALT", new(x + 13, top - 44), 24, cyan, 0.5f);
        font.Draw(batch, $"{world.Player.Y:0.0}", new(x + 13, top + height + 14), 26, Color.White, 0.5f);

        if (world.Boss is { } boss)
        {
            font.Draw(batch, boss.Data.Name, new(960, 90), 30, new Color(255, 80, 120), 0.5f);
            Fill(batch, 660, 134, 600, 14, Color.Black * 0.6f);
            Fill(batch, 660, 134, 600f * boss.Health / boss.Data.Health, 14, new Color(255, 60, 100));
        }

        if (low && time % 0.8f < 0.5f)
            font.Draw(batch, "LOW FUEL", new(434, 930), 30, Color.OrangeRed, 0.5f);
    }
}
