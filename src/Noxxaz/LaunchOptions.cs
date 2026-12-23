namespace Noxxaz;

/// <param name="CaptureDirectory">When set, the game plays itself, saves screenshots here and exits.</param>
public sealed record LaunchOptions(int Stage, string? CaptureDirectory, bool Fullscreen, bool Flat, int Ship)
{
    public static LaunchOptions Parse(string[] args)
    {
        string? Value(string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        var stage = int.TryParse(Value("--stage"), out var s) ? Math.Clamp(s, 1, 5) : 1;
        var ship = int.TryParse(Value("--ship"), out var n) ? Math.Clamp(n, 1, 3) - 1 : 0;
        return new(stage, Value("--capture"), args.Contains("--fullscreen"), args.Contains("--flat"), ship);
    }
}
