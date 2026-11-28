/// Las 12 mejoras del MVP (ERS 5.3). Se eligen 1 de 3 al subir de nivel y duran toda la partida (RF-22, RF-23).
public enum UpgradeKind
{
    Danio,
    Velocidad,
    Cadencia,
    Escudo,
    Vida,
    Rebote,
    RoboVida,
    Recarga,
    Energia,
    Atravesar,
    Iman,
    DobleDisparo,
}

/// Cuántas veces tiene cada mejora un héroe. Se guarda en 4 bits por mejora dentro de un ulong
/// para mandarlo en una sola variable de red.
public struct UpgradeSet
{
    public const int Count = 12;
    public const int ShardsPerLevel = 5;
    public const int MaxLevel = 6;

    public ulong Packed;

    public UpgradeSet(ulong packed) => Packed = packed;

    public int this[UpgradeKind k] => (int)((Packed >> ((int)k * 4)) & 0xF);

    public void Add(UpgradeKind k)
    {
        int v = this[k];
        if (v >= 15) return;
        Packed &= ~(0xFUL << ((int)k * 4));
        Packed |= (ulong)(v + 1) << ((int)k * 4);
    }

    public float DamageScale => 1f + 0.2f * this[UpgradeKind.Danio];
    public float SpeedScale => 1f + 0.15f * this[UpgradeKind.Velocidad];
    public float RateScale => 1f + 0.25f * this[UpgradeKind.Cadencia];
    public int BonusShield => 2 * this[UpgradeKind.Escudo];
    public int BonusHealth => this[UpgradeKind.Vida];
    public int Bounces => this[UpgradeKind.Rebote];
    public int HealOnKill => 2 * this[UpgradeKind.RoboVida];
    public float CooldownScale => UnityEngine.Mathf.Pow(0.8f, this[UpgradeKind.Recarga]);
    public float EnergyScale => 1f + 0.5f * this[UpgradeKind.Energia];
    public int Pierce => this[UpgradeKind.Atravesar];
    public float MagnetScale => this[UpgradeKind.Iman] > 0 ? 2f * this[UpgradeKind.Iman] : 1f;
    public int ExtraShots => this[UpgradeKind.DobleDisparo];

    public static string Name(UpgradeKind k) => k switch
    {
        UpgradeKind.Danio => "+20% de daño",
        UpgradeKind.Velocidad => "+15% de velocidad",
        UpgradeKind.Cadencia => "+25% de cadencia",
        UpgradeKind.Escudo => "+2 de escudo",
        UpgradeKind.Vida => "+1 de vida máxima",
        UpgradeKind.Rebote => "Balas que rebotan 1 vez",
        UpgradeKind.RoboVida => "Cura 2 al hacer una baja",
        UpgradeKind.Recarga => "-20% de recarga de habilidad",
        UpgradeKind.Energia => "+50% de energía máxima",
        UpgradeKind.Atravesar => "Balas que atraviesan 1 rival",
        UpgradeKind.Iman => "Imán de runas (radio x2)",
        UpgradeKind.DobleDisparo => "Disparo doble al 50% de daño",
        _ => k.ToString(),
    };
}
