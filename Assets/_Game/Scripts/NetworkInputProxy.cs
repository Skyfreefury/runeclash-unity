/// Entrada de un jugador remoto vista desde el servidor. La mira y el botón de ataque llegan por
/// variables de red que escribe el dueño; habilidades, forja y clase llegan por RPC
/// y se consumen en el siguiente fotograma del servidor.
public class NetworkInputProxy : HeroInput
{
    bool skill, quick, extra, forge, dodge;
    int classIndex = -1;
    int choice = -1;

    public void QueueChoice(int index) => choice = index;

    public void QueueSkill() => skill = true;
    public void QueueQuick() => quick = true;
    public void QueueExtra() => extra = true;
    public void QueueForge() => forge = true;
    public void QueueDodge() => dodge = true;
    public void QueueClass(int index) => classIndex = index;

    public override void Tick(HeroController hero)
    {
        AimWorld = hero.RemoteAim;
        AttackHeld = hero.RemoteAttackHeld;
        SkillPressed = skill;
        QuickPressed = quick;
        ExtraPressed = extra;
        ForgePressed = forge;
        DodgePressed = dodge;
        ClassPressed = classIndex;
        ChoicePressed = choice;
        choice = -1;
        skill = quick = extra = forge = dodge = false;
        classIndex = -1;
    }
}
