using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Noxxaz.Rendering;

/// <summary>Bitmap text from the atlas made by tools/make_font.py.</summary>
public sealed class Font
{
    private const float BaseSize = 64;
    private readonly Texture2D _atlas;
    private readonly Dictionary<char, (Rectangle Source, float Advance)> _glyphs = [];

    public Font(Assets assets)
    {
        _atlas = assets.Find("Fonts/orbitron.png") ?? throw new FileNotFoundException("Font atlas missing.");
        var json = File.ReadAllText(Path.Combine(assets.Root, "Fonts", "orbitron.json"));
        foreach (var (key, g) in JsonSerializer.Deserialize<Dictionary<string, float[]>>(json)!)
            _glyphs[key[0]] = (new((int)g[0], (int)g[1], (int)g[2], (int)g[3]), g[4]);
    }

    /// <summary>The retro style being drawn, if any.</summary>
    public RetroStyle? Style { get; set; }

    public float Width(string text, float size) =>
        text.Sum(c => _glyphs.GetValueOrDefault(c).Advance) * size / BaseSize;

    public void Draw(SpriteBatch batch, string text, Vector2 position, float size, Color color, float align = 0)
    {
        if (Style is not null) color = Style.Text(color);
        var scale = size / BaseSize;
        position.X -= Width(text, size) * align;
        var shadow = new Color((byte)0, (byte)0, (byte)0, color.A);
        foreach (var c in text)
        {
            if (!_glyphs.TryGetValue(c, out var glyph)) continue;
            var at = position - new Vector2(6 * scale);
            batch.Draw(_atlas, at + new Vector2(Math.Max(2, size / 14)), glyph.Source, shadow * 0.8f, 0, default, scale, SpriteEffects.None, 0);
            batch.Draw(_atlas, at, glyph.Source, color, 0, default, scale, SpriteEffects.None, 0);
            position.X += glyph.Advance * scale;
        }
    }

    /// <summary>Breaks text into lines no wider than <paramref name="width"/>.</summary>
    public List<string> Wrap(string text, float size, float width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' '))
        {
            var next = line.Length == 0 ? word : $"{line} {word}";
            if (Width(next, size) > width && line.Length > 0)
            {
                lines.Add(line);
                line = word;
            }
            else line = next;
        }
        lines.Add(line);
        return lines;
    }
}
