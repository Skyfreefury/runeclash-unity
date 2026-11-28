using UnityEngine;

/// Lo que quiere hacer un héroe en este fotograma. Lo rellena el jugador (PlayerHeroInput)
/// o un bot (BotBrain), así los dos usan exactamente el mismo HeroController.
public abstract class HeroInput : MonoBehaviour
{
    public Vector2 Move { get; protected set; }
    public Vector2 AimWorld { get; protected set; }
    public bool AttackHeld { get; protected set; }
    public bool SkillPressed { get; protected set; }
    /// Habilidad corta de la tecla Q.
    public bool QuickPressed { get; protected set; }
    /// Habilidad corta de la tecla E.
    public bool ExtraPressed { get; protected set; }
    public bool ForgePressed { get; protected set; }
    /// Esquiva de la tecla Espacio.
    public bool DodgePressed { get; protected set; }
    /// Índice de clase pedido con las teclas de prueba 1, 2... o -1.
    public int ClassPressed { get; protected set; } = -1;
    /// Mejora elegida (0, 1 o 2) al subir de nivel, o -1 (ERS RF-22).
    public int ChoicePressed { get; protected set; } = -1;

    /// HeroController lo llama al principio de su Update.
    public abstract void Tick(HeroController hero);
}
