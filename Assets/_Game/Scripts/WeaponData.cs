using UnityEngine;

/// Efecto especial de las armas legendarias (docs/CLASES.md, sección 5).
public enum WeaponSpecial
{
    Ninguno,
    /// Cada tajo lanza además una onda que atraviesa rivales.
    OndaDeLuz,
    /// Cada N disparos sale un proyectil especial (meteoro que explota en área).
    CadaNDisparos,
    /// Cada golpe hace caer un rayo en área sobre el objetivo (Martillo del Ocaso).
    RayoAlGolpear,
    /// Cada baja con esta arma recarga la habilidad al momento (Colmillos de Medianoche).
    BajaRecargaHabilidad,
}

/// Datos de un arma. Cada arma pertenece a una sola clase (docs/CLASES.md, sección 5). Viven en Assets/_Game/Data/Weapons para equilibrar sin tocar código (ERS RNF-05).
[CreateAssetMenu(menuName = "Runeclash/Arma", fileName = "Arma")]
public class WeaponData : ScriptableObject
{
    public string displayName = "Arma";
    public Sprite sprite;
    [Tooltip("Segunda arma en la otra mano (katanas gemelas). Vacío: una sola arma.")]
    public Sprite offhandSprite;
    [Tooltip("Distancia del centro del arma al héroe, en unidades.")]
    public float holdDistance = 0.4f;

    [Header("Ataque")]
    public bool melee;
    public int damage = 1;
    public float attacksPerSecond = 4f;
    public int energyCost;
    public float shake = 0.05f;

    [Header("Carga (arcos): se mantiene pulsado y dispara al soltar o al llegar al máximo")]
    [Tooltip("0 = sin carga. Segundos hasta la carga completa.")]
    public float chargeTime;
    [Tooltip("Daño con la carga mínima. Con la carga completa hace 'damage'.")]
    public int chargeMinDamage = 1;

    [Header("Proyectil")]
    public Bullet projectile;
    public float projectileSpeed = 12f;
    public int projectileCount = 1;
    public float spreadDegrees = 4f;
    public float recoil = 0.125f;
    [Tooltip("Rivales que atraviesa antes de pararse.")]
    public int pierceCount;
    [Tooltip("Veces que rebota en los muros.")]
    public int wallBounces;
    [Tooltip("Saltos a otros rivales cercanos tras el impacto (rayo en cadena).")]
    public int chainCount;
    public float chainRange = 4f;
    [Tooltip("Grados por segundo que gira hacia el rival más cercano (0 = recto).")]
    public float homingDegrees;
    [Tooltip("Zona que deja al chocar (nube de veneno). Objeto de red.")]
    public SkillZone zoneOnHit;

    [Header("Cuerpo a cuerpo")]
    public float meleeRange = 1.3f;
    public float meleeArcDegrees = 110f;
    public GameObject slashEffect;

    [Header("Efectos al golpear")]
    [Tooltip("Daño de veneno total, repartido en poisonSeconds.")]
    public int poisonDamage;
    public float poisonSeconds = 2f;
    [Tooltip("Segundos sin poder moverse ni atacar.")]
    public float stunSeconds;
    [Tooltip("Cura al que ataca 1 de vida cada N golpes (0 = nunca).")]
    public int healEveryHits;
    [Tooltip("Vida que da a los aliados que toca (los proyectiles se paran en ellos).")]
    public int healAllies;

    [Header("Legendaria")]
    public WeaponSpecial special;
    public Bullet specialProjectile;
    public int specialDamage = 2;
    public float specialSpeed = 12f;
    [Tooltip("Para CadaNDisparos: cada cuántos disparos sale el proyectil especial.")]
    public int specialEvery = 5;
    [Tooltip("Para RayoAlGolpear: radio del rayo.")]
    public float specialRadius = 1.4f;
    public GameObject specialEffect;
}
