using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Noxxaz.Rendering;

namespace Noxxaz.Screens;

/// <summary>A list of settings and a Back row, laid out on the 1920×1080 canvas.</summary>
public sealed class OptionsMenu(SaveData save, IReadOnlyList<OptionsMenu.Item> items)
{
    /// <param name="Change">Steps the setting down (-1) or up (+1).</param>
    public sealed record Item(string Label, Func<string> Value, Action<int> Change);

    private int _row;

    public bool OnBack => _row == items.Count;

    public void Open() => _row = 0;

    public void Move(int step) => _row = (_row + step + items.Count + 1) % (items.Count + 1);

    public void Change(int step)
    {
        items[_row].Change(step);
        save.Save();
    }

    public void Draw(SpriteBatch batch, Font font, Hud hud, bool controller)
    {
        const float top = 230, spacing = 68, size = 32;
        var cyan = new Color(120, 230, 255);
        font.Draw(batch, "OPTIONS", new(960, 90), 80, cyan, 0.5f);

        for (var i = 0; i <= items.Count; i++)
        {
            var y = top + i * spacing + (i == items.Count ? 24 : 0);
            var chosen = i == _row;
            if (chosen) hud.Fill(batch, 420, y - 14, 1080, 60, cyan * 0.18f);
            var color = chosen ? Color.White : Color.Gray;
            if (i == items.Count)
            {
                font.Draw(batch, "BACK", new(960, y), size, color, 0.5f);
                continue;
            }
            font.Draw(batch, items[i].Label, new(460, y), size, color);
            font.Draw(batch, items[i].Value(), new(1460, y), size, chosen ? cyan : color, 1);
        }

        font.Draw(batch, controller ? "D-PAD / STICK choose and change    B back"
            : "UP / DOWN choose    LEFT / RIGHT change    ESC back", new(960, 925), 26, cyan, 0.5f);
    }
}
