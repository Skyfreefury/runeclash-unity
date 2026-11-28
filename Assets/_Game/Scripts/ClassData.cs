using System;
using UnityEngine;

/// Habilidades de clase implementadas. Se añaden más al sumar clases (docs/CLASES.md).
public enum ClassSkill
{
    MurallaDeEscudo,
    Parpadeo,
    Consagracion,
    Sombra,
    Cepo,
    DrenarVida,
    Egida,
    Torreta,
}

/// Un arma de la clase y cómo se desbloquea (docs/CLASES.md, sección 2).
/// Se desbloquea al llegar a las bajas o a los segundos de partida, lo que llegue antes.
/// Si runeCost es mayor que 0 solo se consigue en la forja (F4).
[Serializable]
public class WeaponUnlock
{
    public WeaponData weapon;
    public int kills;
    public float seconds;
    public int runeCost;

    public bool IsStarting => kills <= 0 && seconds <= 0f && runeCost <= 0;
    public bool IsForge => runeCost > 0;

    public bool Reached(int heroKills, float matchSeconds) =>
        !IsForge && (IsStarting || heroKills >= kills || matchSeconds >= seconds);

    public string Requirement => IsStarting ? "inicial"
        : IsForge ? $"forja: {runeCost} runas"
        : $"{kills} bajas o minuto {seconds / 60f:0}";
}

/// Datos de una clase: atributos, sus 4 armas exclusivas y su habilidad.
[CreateAssetMenu(menuName = "Runeclash/Clase", fileName = "Clase")]
public class ClassData : ScriptableObject
{
    public string displayName = "Clase";
    public string role = "Rol";
    public Sprite body;

    [Header("Animación (fotogramas de docs/ARTE.md; si faltan se usa el balanceo por código)")]
    public Sprite[] idleFrames;
    public Sprite[] walkFrames;
    public Sprite[] hurtFrames;
    public Sprite[] deathFrames;
    public Sprite portrait;
    public bool HasFrames => idleFrames != null && idleFrames.Length > 0;

    [Header("Atributos")]
    public int maxHealth = 6;
    public int maxShield = 4;
    public int maxEnergy = 180;
    public float energyRegenPerSecond = 2f;
    public float moveSpeed = 5.5f;

    [Header("Armas exclusivas, de la inicial a la legendaria")]
    public WeaponUnlock[] weapons = Array.Empty<WeaponUnlock>();

    [Header("Habilidad")]
    public ClassSkill skill;
    public string skillName = "Habilidad";
    public float skillCooldown = 10f;
    public float skillDuration;
    [Tooltip("Muralla: fracción de velocidad perdida. Parpadeo: distancia en casillas. Égida: escudo extra. Drenar: alcance.")]
    public float skillValue;
    [Tooltip("Objeto de red que crea la habilidad: zona, cepo o torreta.")]
    public GameObject skillPrefab;
    [Tooltip("Efecto visual de la habilidad (destello del drenaje, de la égida).")]
    public GameObject skillEffect;
    [TextArea] public string passive;
}
