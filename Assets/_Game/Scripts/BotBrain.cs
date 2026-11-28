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

    public override void Tick(HeroController hero)
    {
        SkillPressed = false;
        SwapPressed = false;
        ForgePressed = false;
        ClassPressed = -1;
        AttackHeld = false;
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

        ForgePressed = hero.CanForge;
        // Usa siempre la mejor arma desbloqueada (la última).
        if (hero.ActiveIndex != hero.Unlocked.Count - 1) SwapPressed = true;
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
        bool melee = weapon != null && weapon.melee;

        // Apunta con adelanto según la velocidad del rival y un error que depende de la dificultad.
        Vector2 aimPoint = targetPos;
        if (!melee && weapon != null && weapon.projectileSpeed > 0f)
            aimPoint += target.Velocity * (dist / weapon.projectileSpeed) * 0.8f;
        float error = AimErrorDegrees * aimNoise.x;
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
            AttackHeld = canShoot && dist < weapon.meleeRange + 0.4f;
        }
        else
        {
            strafeTimer -= Time.deltaTime;
            if (strafeTimer <= 0f) { strafeTimer = Random.Range(0.8f, 1.8f); strafeSign = Random.value < 0.5f ? -1f : 1f; }
            Vector2 radial = dist > preferredRange + 1.5f ? to.normalized : dist < preferredRange - 1.5f ? -to.normalized : Vector2.zero;
            Vector2 side = new Vector2(-to.y, to.x).normalized * strafeSign * 0.8f;
            Move = SafeDirection(pos, (radial + side).normalized, nav);
            AttackHeld = canShoot && dist < 11f;
        }

        UseSkill(hero, pos, to, dist, lowHealth, melee);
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
        }
    }

    /// Sin rival a la vista: recoge la runa más cercana si está más cerca que el rival;
    /// si no, va hacia el rival vivo más cercano por la ruta, o pasea.
    void Hunt(HeroController hero, Vector2 pos, GridNav nav)
    {
        Rune rune = null;
        float runeDist = runeSearchRange;
        foreach (var r in Rune.All)
        {
            if (!r.CanBePicked) continue;
            float d = Vector2.Distance(pos, r.transform.position);
            if (d < runeDist) { runeDist = d; rune = r; }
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
        if (rune != null && (closest == null || runeDist < best)) goal = rune.transform.position;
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
