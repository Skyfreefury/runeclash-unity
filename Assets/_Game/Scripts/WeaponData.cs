using UnityEngine;

/// Efecto especial de las armas legendarias (docs/CLASES.md, sección 5).
public enum WeaponSpecial
{
    Ninguno,
    /// Cada tajo lanza además una onda que atraviesa rivales.
    OndaDeLuz,
    /// Cada N disparos sale un proyectil especial (meteoro que explota en área).
    CadaNDisparos,
}

/// Datos de un arma. Cada arma pertenece a una sola clase (docs/CLASES.md, sección 5). Viven en Assets/_Game/Data/Weapons para equilibrar sin tocar código (ERS RNF-05).
[CreateAssetMenu(menuName = "Runeclash/Arma", fileName = "Arma")]
public class WeaponData : ScriptableObject
{
    public string displayName = "Arma";
    public Sprite sprite;
    [Tooltip("Distancia del centro del arma al héroe, en unidades.")]
    public float holdDistance = 0.4f;

    [Header("Ataque")]
    public bool melee;
    public int damage = 1;
    public float attacksPerSecond = 4f;
    public int energyCost;
    public float shake = 0.05f;

    [Header("Proyectil")]
    public Bullet projectile;
    public float projectileSpeed = 12f;
    public int projectileCount = 1;
    public float spreadDegrees = 4f;
    public float recoil = 0.125f;

    [Header("Cuerpo a cuerpo")]
    public float meleeRange = 1.3f;
    public float meleeArcDegrees = 110f;
    public GameObject slashEffect;

    [Header("Legendaria")]
    public WeaponSpecial special;
    public Bullet specialProjectile;
    public int specialDamage = 2;
    public float specialSpeed = 12f;
    [Tooltip("Para CadaNDisparos: cada cuántos disparos sale el proyectil especial.")]
    public int specialEvery = 5;
}
