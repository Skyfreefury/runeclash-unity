/// Entrada de un jugador remoto vista desde el servidor. La mira y el botón de ataque llegan por
/// variables de red que escribe el dueño; habilidad, cambio de arma, forja y clase llegan por RPC
/// y se consumen en el siguiente fotograma del servidor.
public class NetworkInputProxy : HeroInput
{
    bool skill, swap, forge;
    int classIndex = -1;
    int choice = -1;

    public void QueueChoice(int index) => choice = index;

    public void QueueSkill() => skill = true;
    public void QueueSwap() => swap = true;
    public void QueueForge() => forge = true;
    public void QueueClass(int index) => classIndex = index;

    public override void Tick(HeroController hero)
    {
        AimWorld = hero.RemoteAim;
        AttackHeld = hero.RemoteAttackHeld;
        SkillPressed = skill;
        SwapPressed = swap;
        ForgePressed = forge;
        ClassPressed = classIndex;
        ChoicePressed = choice;
        choice = -1;
        skill = swap = forge = false;
        classIndex = -1;
    }
}
