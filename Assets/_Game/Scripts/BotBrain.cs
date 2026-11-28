using System.Collections.Generic;
using UnityEngine;

public enum BotDifficulty
{
    Facil,
    Normal,
    Dificil,
}

/// Bot (ERS 3.6). Rellena el mismo HeroInput que el jugador, así juega con las mismas reglas.
/// Busca al rival visible más cercano; si no ve a nadie, va hacia el rival más cercano por la ruta A*.
/// Cuerpo a cuerpo: se acerca y golpea. A distancia: mantiene unas 5 casillas y se mueve de lado.
/// Con poca vida se retira. Usa la habilidad de su clase cuando le conviene.
/// Sin rivales a la vista recoge runas cercanas, y forja la legendaria en cuanto le llega.
public class BotBrain : HeroInput
{
    [SerializeField] BotDifficulty difficulty = BotDifficulty.Normal;
    [SerializeField] float sightRange = 14f;
    [SerializeField] float preferredRange = 5f;
    [SerializeField] float retreatHealth = 0.3f;
    [SerializeField] float runeSearchRange = 12f;

    HeroController target;
    int team = -1;
    List<Vector2> path = new();
    float repathTimer;
    float thinkTimer;
    float reactionTimer;
    float strafeTimer;
    float strafeSign = 1f;
    Vector2 aimNoise;
    Vector2 wanderGoal;
    bool hasWanderGoal;
    float stuckCheckTimer = 1f;
    Vector2 lastCheckPos;
    float unstickTimer;
    Vector2 unstickGoal;

    float AimErrorDegrees => difficulty switch { BotDifficulty.Facil => 18f, BotDifficulty.Dificil => 4f, _ => 9f };
    float ReactionTime => difficulty switch { BotDifficulty.Facil => 0.45f, BotDifficulty.Dificil => 0.12f, _ => 0.25f };

    public HeroController Target => target;

    public void SetDifficulty(BotDifficulty value) => difficulty = value;

    int requestedClass = -1;

    /// Grabación del tráiler: cambia a esta clase en el siguiente fotograma.
    public void RequestClass(int index) => requestedClass = index;

    public override void Tick(HeroController hero)
    {
        SkillPressed = false;
        QuickPressed = false;
        ExtraPressed = false;
        ForgePressed = false;
        DodgePressed = false;
        ClassPressed = requestedClass;
        requestedClass = -1;
        AttackHeld = false;
        // Sube de nivel: elige una de las 3 mejoras al azar.
        ChoicePressed = hero.HasChoice ? Random.Range(0, 3) : -1;
        if (!hero.IsAlive || GridNav.Instance == null)
        {
            Move = Vector2.zero;
            target = null;
            return;
        }

        var nav = GridNav.Instance;
        Vector2 pos = hero.transform.position;
        team = hero.Team;

        thinkTimer -= Time.deltaTime;
        if (thinkTimer <= 0f)
        {
            thinkTimer = 0.2f;
            var previous = target;
            target = FindVisibleEnemy(hero, pos, nav);
            if (target != previous) reactionTimer = ReactionTime;
            aimNoise = Random.insideUnitCircle;
        }
        reactionTimer -= Time.deltaTime;

        if (unstickTimer > 0f)
        {
            // Atascado contra una esquina: camina 1 s hacia un punto libre cercano y recalcula la ruta.
            unstickTimer -= Time.deltaTime;
            Move = (unstickGoal - pos).normalized;
            path.Clear();
        }
        else if (target != null) Fight(hero, pos, nav);
        else Hunt(hero, pos, nav);
        CheckStuck(pos, nav);
        BreakCrateInTheWay(pos);

        ForgePressed = hero.CanForge;
        // Fuera de combate, la Sacerdotisa y la Paladina se curan con sus habilidades cortas.
        if (target == null && hero.Health.Current < hero.Health.MaxHealth)
        {
            if (hero.QuickCooldownLeft <= 0f && hero.Class.quick.kind == MiniSkill.LuzSanadora) QuickPressed = true;
            if (hero.ExtraCooldownLeft <= 0f && hero.Class.extra.kind == MiniSkill.Bendicion) ExtraPressed = true;
        }
    }

    /// Sin rival a la vista, rompe la caja que tenga delante (le bloquea o le da esquirlas).
    void BreakCrateInTheWay(Vector2 pos)
    {
        if (target != null) return;
        foreach (var c in Crate.All)
        {
            Vector2 to = (Vector2)c.transform.position - pos;
            if (to.magnitude > 1.6f) continue;
            if (Move.sqrMagnitude > 0.01f && Vector2.Dot(to.normalized, Move.normalized) < 0.2f && unstickTimer <= 0f) continue;
            AimWorld = c.transform.position;
            AttackHeld = true;
            return;
        }
    }

    /// Si quiere moverse pero lleva 1 s sin avanzar 0,2 casillas, se considera atascado.
    void CheckStuck(Vector2 pos, GridNav nav)
    {
        stuckCheckTimer -= Time.deltaTime;
        if (stuckCheckTimer > 0f) return;
        stuckCheckTimer = 1f;
        bool wantsToMove = Move.sqrMagnitude > 0.01f;
        if (wantsToMove && Vector2.Distance(pos, lastCheckPos) < 0.2f && unstickTimer <= 0f)
        {
            unstickGoal = nav.RandomWalkable(pos, 3, team);
            unstickTimer = 1f;
        }
        lastCheckPos = pos;
    }

    /// Un rival dentro de su propia base no se puede alcanzar (ERS RF-32): no se persigue.
    static bool Protected(HeroController other) => TeamBase.InOwnBase(other.transform.position, other.Team);

    HeroController FindVisibleEnemy(HeroController hero, Vector2 pos, GridNav nav)
    {
        HeroController best = null;
        float bestDist = sightRange;
        foreach (var other in HeroController.All)
        {
            if (!hero.IsEnemy(other) || !other.IsAlive || Protected(other)) continue;
            float d = Vector2.Distance(pos, other.transform.position);
            // Un rival en las sombras solo se ve a menos de 1,5 casillas.
            if (other.IsHidden && d > 1.5f) continue;
            if (d < bestDist && nav.HasLineOfSight(pos, other.transform.position)) { bestDist = d; best = other; }
        }
        return best;
    }

    void Fight(HeroController hero, Vector2 pos, GridNav nav)
    {
        Vector2 targetPos = target.transform.position;
        Vector2 to = targetPos - pos;
        float dist = to.magnitude;
        var weapon = hero.ActiveWeapon;
        bool melee = (weapon != null && weapon.melee) || hero.IsBear;

        // Apunta con adelanto según la velocidad del rival y un error que depende de la dificultad.
        Vector2 aimPoint = targetPos;
        // Cargando el Disparo letal: la flecha va a 30 casillas por segundo y apunta con más cuidado.
        bool lethal = hero.LethalCharge01 > 0f;
        float shotSpeed = lethal ? 30f : weapon != null ? weapon.projectileSpeed : 0f;
        if ((lethal || !melee) && shotSpeed > 0f)
            aimPoint += target.Velocity * (dist / shotSpeed) * 0.8f;
        float error = AimErrorDegrees * aimNoise.x * (lethal ? 0.3f : 1f);
        Vector2 aimDir = Quaternion.Euler(0f, 0f, error) * (aimPoint - pos);
        AimWorld = pos + aimDir;

        bool lowHealth = hero.Health.Current <= hero.Health.MaxHealth * retreatHealth;
        bool canShoot = reactionTimer <= 0f;

        if (lowHealth && !melee)
        {
            Move = SafeDirection(pos, -to.normalized, nav);
            AttackHeld = canShoot && dist < 10f;
        }
        else if (melee)
        {
            Move = dist > 0.9f ? FollowPathOrDirect(pos, targetPos, nav) : Vector2.zero;
            AttackHeld = canShoot && dist < (hero.IsBear ? 1.8f : weapon.meleeRange + 0.4f);
        }
        else
        {
            strafeTimer -= Time.deltaTime;
            if (strafeTimer <= 0f) { strafeTimer = Random.Range(0.8f, 1.8f); strafeSign = Random.value < 0.5f ? -1f : 1f; }
            Vector2 radial = dist > preferredRange + 1.5f ? to.normalized : dist < preferredRange - 1.5f ? -to.normalized : Vector2.zero;
            Vector2 side = new Vector2(-to.y, to.x).normalized * strafeSign * 0.8f;
            Move = SafeDirection(pos, (radial + side).normalized, nav);
            AttackHeld = canShoot && dist < 11f;
            // Arcos: de cerca suelta a media carga; de lejos espera a la carga completa.
            if (AttackHeld && weapon != null && weapon.chargeTime > 0f && hero.Weapon.Charge01 >= (dist < 6f ? 0.6f : 0.95f))
                AttackHeld = false;
        }

        UseSkill(hero, pos, to, dist, lowHealth, melee);
        // Esquiva: los de distancia saltan atrás si los tienen encima; los de cuerpo a cuerpo ruedan para acercarse.
        if (reactionTimer <= 0f && hero.DodgeCooldownLeft <= 0f)
        {
            if (hero.Class.rollDodge) DodgePressed = dist > 3f && dist < 5.5f && Move.sqrMagnitude > 0.01f && Random.value < 0.05f;
            else DodgePressed = dist < 2.2f || (lowHealth && Random.value < 0.03f);
        }
        if (reactionTimer <= 0f)
        {
            if (hero.QuickCooldownLeft <= 0f && WantsMini(hero, hero.Class.quick.kind, dist, lowHealth)) QuickPressed = true;
            if (hero.ExtraCooldownLeft <= 0f && WantsMini(hero, hero.Class.extra.kind, dist, lowHealth)) ExtraPressed = true;
        }
    }

    /// Cuándo usa un bot cada habilidad corta, según la distancia al rival y su vida.
    static bool WantsMini(HeroController hero, MiniSkill kind, float dist, bool lowHealth) => kind switch
    {
        MiniSkill.Carga => dist > 1.5f && dist < 5.5f,
        MiniSkill.DisparoLetal => dist > 4.5f && dist < 12f,
        MiniSkill.BolaFuego => dist < 9f,
        MiniSkill.Congelacion => dist < 5.5f,
        MiniSkill.Diablillos => dist < 7f,
        MiniSkill.Iaido => dist > 1.2f && dist < 3.8f,
        MiniSkill.Parada => dist < 2f || (lowHealth && dist < 6f),
        MiniSkill.Juicio => dist < 3.5f,
        MiniSkill.GritoDeGuerra => dist < 6f || lowHealth,
        MiniSkill.NovaEscarcha => dist < 2.3f,
        MiniSkill.EscudoMana => lowHealth || (dist < 6f && hero.Energy.Current > 80f),
        MiniSkill.Bendicion => hero.Health.Current < hero.Health.MaxHealth,
        MiniSkill.PasoSombrio => dist > 1.5f && dist < 4f,
        MiniSkill.HojaEnvenenada => dist < 3f,
        MiniSkill.Voltereta => dist < 2.5f,
        MiniSkill.LluviaFlechas => dist < 6f,
        MiniSkill.CharcoPlaga => dist < 5f,
        MiniSkill.Maldicion => dist < 7f,
        MiniSkill.LuzSanadora => hero.Health.Current < hero.Health.MaxHealth,
        MiniSkill.Destello => dist < 2.3f,
        MiniSkill.Granada => dist < 6f,
        MiniSkill.Sobrecarga => dist < 8f,
        MiniSkill.Torbellino => dist < 1.9f,
        MiniSkill.SaltoBrutal => dist > 2f && dist < 5f,
        MiniSkill.PalmaChi => dist < 8f,
        MiniSkill.PasoViento => dist > 2f && dist < 4.5f,
        MiniSkill.InvocarEsqueleto => dist < 8f,
        MiniSkill.ExplosionCadaver => dist < 6f && HasSkeletonNear(hero),
        MiniSkill.TotemRayos => dist < 5f,
        MiniSkill.CadenaRayos => dist < 7f,
        MiniSkill.Rejuvenecer => hero.Health.Current < hero.Health.MaxHealth,
        MiniSkill.Raices => dist < 5.5f,
        _ => false,
    };

    /// Explosión de cadáver: solo si alguno de sus esqueletos tiene a un rival a 1,6 casillas.
    static bool HasSkeletonNear(HeroController hero)
    {
        foreach (var imp in Imp.Alive)
        {
            if (imp == null || imp.Owner != hero) continue;
            foreach (var h in HeroController.All)
                if (hero.IsEnemy(h) && h.IsAlive && Vector2.Distance(h.transform.position, imp.transform.position) < 1.6f) return true;
        }
        return false;
    }

    void UseSkill(HeroController hero, Vector2 pos, Vector2 to, float dist, bool lowHealth, bool melee)
    {
        if (hero.SkillCooldownLeft > 0f) return;
        switch (hero.Class.skill)
        {
            case ClassSkill.MurallaDeEscudo:
                bool targetRanged = target.ActiveWeapon != null && !target.ActiveWeapon.melee;
                if ((targetRanged && dist < 9f) || lowHealth) SkillPressed = true;
                break;
            case ClassSkill.Parpadeo:
                // Escapa si le tienen encima o va mal de vida; si no, salta para acercarse a rango.
                if (dist < 2.5f || lowHealth)
                {
                    AimWorld = pos - to.normalized * 4f;
                    SkillPressed = true;
                }
                else if (!melee && dist > preferredRange + 4f)
                {
                    SkillPressed = true;
                }
                break;
            case ClassSkill.Consagracion:
                if (dist < 2.5f || lowHealth) SkillPressed = true;
                break;
            case ClassSkill.MartilloSagrado:
                if (dist < 2.6f) SkillPressed = true;
                break;
            case ClassSkill.TormentaAcero:
                if (dist < 1.6f) SkillPressed = true;
                break;
            case ClassSkill.Sombra:
                if ((dist < 8f && dist > 2f) || lowHealth) SkillPressed = true;
                break;
            case ClassSkill.Cepo:
                if (dist < 6f) SkillPressed = true;
                break;
            case ClassSkill.DrenarVida:
                if (dist < hero.Class.skillValue - 0.5f) SkillPressed = true;
                break;
            case ClassSkill.Egida:
                if (lowHealth || (dist < 7f && hero.Health.Shield < hero.Health.MaxShield)) SkillPressed = true;
                break;
            case ClassSkill.Torreta:
                if (dist < 9f) SkillPressed = true;
                break;
            case ClassSkill.Furia:
            case ClassSkill.RafagaPunos:
                if (dist < 2f) SkillPressed = true;
                break;
            case ClassSkill.FormaOso:
                if (dist < 4f || lowHealth) SkillPressed = true;
                break;
            case ClassSkill.AlzarMuertos:
                if (dist < 8f) SkillPressed = true;
                break;
            case ClassSkill.TotemCuracion:
                if (hero.Health.Current < hero.Health.MaxHealth && dist < 9f) SkillPressed = true;
                break;
        }
    }

    /// Sin rival a la vista: recoge la runa más cercana si está más cerca que el rival;
    /// si no, va hacia el rival vivo más cercano por la ruta, o pasea.
    void Hunt(HeroController hero, Vector2 pos, GridNav nav)
    {
        // Lo más cercano de: runas, esquirlas (si no está al máximo), orbes y cofres cerrados.
        Transform rune = null;
        float runeDist = runeSearchRange;
        foreach (var r in Rune.All)
        {
            if (!r.CanBePicked) continue;
            float d = Vector2.Distance(pos, r.transform.position);
            if (d < runeDist) { runeDist = d; rune = r.transform; }
        }
        foreach (var p in Pickup.All)
        {
            if (!p.CanBePicked || (p.Kind == PickupKind.Esquirla && hero.Level >= UpgradeSet.MaxLevel)) continue;
            float d = Vector2.Distance(pos, p.transform.position);
            if (d < runeDist) { runeDist = d; rune = p.transform; }
        }
        foreach (var c in Chest.All)
        {
            if (c.IsOpen || c.Central) continue;
            float d = Vector2.Distance(pos, c.transform.position);
            if (d < runeDist) { runeDist = d; rune = c.transform; }
        }

        HeroController closest = null;
        float best = float.MaxValue;
        foreach (var other in HeroController.All)
        {
            if (!hero.IsEnemy(other) || !other.IsAlive || Protected(other)) continue;
            float d = Vector2.Distance(pos, other.transform.position);
            if (d < best) { best = d; closest = other; }
        }

        Vector2 goal;
        if (rune != null && (closest == null || runeDist < best)) goal = rune.position;
        else if (closest != null) goal = closest.transform.position;
        else
        {
            if (!hasWanderGoal || Vector2.Distance(pos, wanderGoal) < 1f) { wanderGoal = nav.RandomWalkable(pos, 10, team); hasWanderGoal = true; }
            goal = wanderGoal;
        }
        Move = FollowPathOrDirect(pos, goal, nav);
        if (Move.sqrMagnitude > 0.01f) AimWorld = pos + Move * 3f;
    }

    Vector2 FollowPathOrDirect(Vector2 pos, Vector2 goal, GridNav nav)
    {
        if (nav.HasLineOfSight(pos, goal)) { path.Clear(); return (goal - pos).normalized; }

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f || path.Count == 0)
        {
            repathTimer = 0.5f;
            path = nav.FindPath(pos, goal, team);
        }
        while (path.Count > 0 && Vector2.Distance(pos, path[0]) < 0.35f) path.RemoveAt(0);
        // Atajo: si ve el segundo punto, se salta el primero.
        if (path.Count > 1 && nav.HasLineOfSight(pos, path[1])) path.RemoveAt(0);
        return path.Count > 0 ? (path[0] - pos).normalized : Vector2.zero;
    }

    /// Si la dirección lleva contra un muro, prueba a girar a los lados.
    static Vector2 SafeDirection(Vector2 pos, Vector2 dir, GridNav nav)
    {
        if (dir.sqrMagnitude < 0.0001f) return Vector2.zero;
        foreach (float angle in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f })
        {
            Vector2 d = Quaternion.Euler(0f, 0f, angle) * dir;
            if (nav.IsWalkable(pos + d * 0.8f)) return d;
        }
        return Vector2.zero;
    }
}
