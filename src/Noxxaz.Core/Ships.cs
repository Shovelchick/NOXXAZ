namespace Noxxaz.Core;

/// <param name="Handling">Multiplier on strafe and climb speed.</param>
/// <param name="Response">How quickly the ship rolls into a turn.</param>
/// <param name="Nose">Distance from the ship's centre to the tip of its nose.</param>
public sealed record ShipSpec(
    string Name,
    string Model,
    int Shields,
    float MaxFuel,
    float Handling,
    float Response,
    float MissileCooldown,
    float BombCooldown,
    float Nose)
{
    public static readonly ShipSpec Kestrel = new("KESTREL", "kestrel", 5, 100, 1f, 9, 3, 20, 1.25f);
    public static readonly ShipSpec Swift = new("SWIFT", "swift", 3, 70, 1.35f, 15, 3, 25, 1.45f);
    public static readonly ShipSpec Condor = new("CONDOR", "condor", 7, 130, 0.75f, 6, 6, 18, 1.15f);

    public static IReadOnlyList<ShipSpec> All { get; } = [Kestrel, Swift, Condor];
}
