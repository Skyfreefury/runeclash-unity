using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

/// Héroe en red (ERS 3.2 y RNF-02/03).
/// Movimiento: lo mueve su dueño (el jugador en su PC, o el anfitrión en los bots) y NetworkTransform lo reparte.
/// Combate, daño, bajas, runas, armas y reaparición: los decide solo el servidor y llegan por variables de red.
/// Los clientes repiten los ataques como efecto visual (Weapon.PlayRemote), sin daño.
[RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(Energy))]
public class HeroController : NetworkBehaviour
{
    /// Todos los héroes de la partida en este ordenador, para bots, HUD y reapariciones.
    public static readonly List<HeroController> All = new();

    /// Aviso de bajas en todos los ordenadores: asesino (puede ser null) y víctima.
    public static event Action<HeroController, HeroController> KillHappened;

    /// Solo en el servidor: héroe, runas que llevaba y runas que soltó al morir.
    public static event Action<HeroController, int, int> RunesDropped;

    /// Héroe que controla este ordenador. Null en el servidor dedicado o sin partida.
    public static HeroController Local { get; private set; }
    public static event Action<HeroController> LocalChanged;

    [SerializeField] ClassData[] classes;
    [SerializeField] bool isBot;
    [SerializeField] Transform body;
    [SerializeField] SpriteRenderer bodyRenderer;
    [SerializeField] Weapon weapon;
    [SerializeField] SpriteRenderer shieldVisual;
    [Tooltip("Anillo bajo los pies con el color del equipo (ERS RF-19).")]
    [SerializeField] SpriteRenderer teamRing;
    [SerializeField] GameObject blinkEffect;
    [SerializeField] float acceleration = 70f;
    [SerializeField] float respawnDelay = 3f;
    [SerializeField] float spawnInvulnerability = 2f;
    [SerializeField] float runePickupRadius = 0.6f;

    // Escribe el servidor.
    readonly NetworkVariable<FixedString64Bytes> netName = new();
    readonly NetworkVariable<int> netTeam = new();
    readonly NetworkVariable<int> netClass = new();
    readonly NetworkVariable<int> netKills = new();
    readonly NetworkVariable<int> netDeaths = new();
    readonly NetworkVariable<int> netRunes = new();
    readonly NetworkVariable<int> netHealth = new();
    readonly NetworkVariable<int> netShield = new();
    readonly NetworkVariable<float> netEnergy = new();
    readonly NetworkVariable<bool> netDead = new();
    readonly NetworkVariable<bool> netInvulnerable = new();
    readonly NetworkVariable<bool> netSkillActive = new();
    readonly NetworkVariable<float> netSkillCooldown = new();
    readonly NetworkVariable<float> netRespawnLeft = new();
    readonly NetworkVariable<int> netUnlockedMask = new();
    readonly NetworkVariable<int> netActiveWeapon = new();
    // Escribe el dueño.
    readonly NetworkVariable<Vector2> netAim = new(writePerm: NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<bool> netAttackHeld = new(writePerm: NetworkVariableWritePermission.Owner);

    public string DisplayName => netName.Value.ToString();
    public int Team => netTeam.Value;
    public bool IsBot => isBot;
    public ClassData Class { get; private set; }
    public ClassData[] Classes => classes;
    public Health Health { get; private set; }
    public Energy Energy { get; private set; }
    public HeroInput Input { get; private set; }
    public Weapon Weapon => weapon;
    public List<WeaponData> Unlocked { get; } = new();
    public int ActiveIndex { get; private set; }
    public WeaponData ActiveWeapon => ActiveIndex >= 0 && ActiveIndex < Unlocked.Count ? Unlocked[ActiveIndex] : null;
    public int Kills => netKills.Value;
    public int Deaths => netDeaths.Value;
    public int Runes => netRunes.Value;
    /// Puntos (ERS 2.2): 3 por baja más 1 por runa que lleva encima.
    public int Score => Kills * MatchManager.PointsPerKill + Runes;
    public WeaponUnlock ForgeWeapon => Class != null ? Array.Find(Class.weapons, w => w.IsForge && w.weapon != null) : null;
    public bool CanForge => ForgeWeapon != null && !Unlocked.Contains(ForgeWeapon.weapon) && Runes >= ForgeWeapon.runeCost;
    public float SkillCooldownLeft => netSkillCooldown.Value;
    public bool SkillActive => netSkillActive.Value;
    public float RespawnLeft => netRespawnLeft.Value;
    public Vector2 AimDir { get; private set; } = Vector2.right;
    public Vector2 Velocity { get; private set; }
    public bool IsAlive => IsSpawned && !netDead.Value;
    public Vector2 RemoteAim => netAim.Value;
    public bool RemoteAttackHeld => netAttackHeld.Value;
    public string Toast { get; private set; }
    public float ToastLeft { get; private set; }

    Rigidbody2D rb;
    Collider2D ownCollider;
    NetworkTransform netTransform;
    CameraFollow camFollow;
    NetworkInputProxy proxy;
    float skillTimer;
    float skillCooldown;
    float respawnTimer;
    float bobTime;
    float animTime;
    float hurtTimer;
    float deathTimer = -1f;
    float baseHealTimer;
    Vector2 lastPos;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        ownCollider = GetComponent<Collider2D>();
        netTransform = GetComponent<NetworkTransform>();
        Health = GetComponent<Health>();
        Energy = GetComponent<Energy>();
        proxy = GetComponent<NetworkInputProxy>();
        var cam = Camera.main;
        camFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
        weapon.Attacked += shake => ShakeIfLocal(shake);
        shieldVisual.enabled = false;
    }

    /// Lo llama el servidor antes de Spawn: nombre, equipo y clase iniciales.
    public void ServerSetup(string heroName, int team, int classIndex)
    {
        netName.Value = heroName;
        netTeam.Value = team;
        netClass.Value = Mathf.Clamp(classIndex, 0, classes.Length - 1);
    }

    public override void OnNetworkSpawn()
    {
        All.Add(this);
        lastPos = transform.position;

        // Quién da la entrada a este héroe en este ordenador.
        var player = GetComponent<PlayerHeroInput>();
        var bot = GetComponent<BotBrain>();
        if (isBot) Input = IsServer ? bot : null;
        else if (IsOwner) Input = player;
        else if (IsServer) Input = proxy;
        if (player != null) player.enabled = !isBot && IsOwner;
        if (bot != null) bot.enabled = isBot && IsServer;

        // Solo el dueño simula la física de su héroe; en el resto, NetworkTransform lo coloca.
        if (!IsOwner)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.useFullKinematicContacts = true;
            rb.interpolation = RigidbodyInterpolation2D.None;
        }

        if (IsServer)
        {
            Health.Died += OnDiedServer;
            Health.Blocks = IsBlocked;
            ApplyClassServer(classes[netClass.Value]);
            Health.SetInvulnerable(spawnInvulnerability);
        }
        else
        {
            ApplyClassVisual(netClass.Value);
            netClass.OnValueChanged += (_, v) => ApplyClassVisual(v);
            netUnlockedMask.OnValueChanged += (_, _) => RebuildUnlockedFromNet();
            netActiveWeapon.OnValueChanged += (_, _) => RebuildUnlockedFromNet();
        }
        netDead.OnValueChanged += (_, dead) => SetVisible(!dead);
        netHealth.OnValueChanged += (oldV, newV) =>
        {
            if (newV >= oldV) return;
            ShakeIfLocal(0.12f);
            hurtTimer = 0.25f;
        };
        SetVisible(!netDead.Value);

        if (IsOwner && !isBot)
        {
            Local = this;
            LocalChanged?.Invoke(this);
        }
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
        if (Local == this)
        {
            Local = null;
            LocalChanged?.Invoke(null);
        }
    }

    /// La prueba automática cambia la entrada del jugador por un bot.
    public void SetInput(HeroInput newInput) => Input = newInput;

    public bool IsEnemy(HeroController other) => other != null && other != this && other.Team != Team;

    // ---------- Clase y armas ----------

    void ApplyClassServer(ClassData data)
    {
        Class = data;
        netClass.Value = Array.IndexOf(classes, data);
        bodyRenderer.sprite = data.body;
        Health.Configure(data.maxHealth, data.maxShield);
        Energy.Configure(data.maxEnergy, data.energyRegenPerSecond);
        Unlocked.Clear();
        ActiveIndex = 0;
        RefreshUnlocks(false);
        skillCooldown = 0f;
        skillTimer = 0f;
        ShowToast(data.displayName);
    }

    void ApplyClassVisual(int index)
    {
        Class = classes[Mathf.Clamp(index, 0, classes.Length - 1)];
        bodyRenderer.sprite = Class.body;
        Health.Configure(Class.maxHealth, Class.maxShield);
        Energy.Configure(Class.maxEnergy, Class.energyRegenPerSecond);
        RebuildUnlockedFromNet();
    }

    /// En los clientes: reconstruye las armas desbloqueadas a partir de la máscara del servidor.
    void RebuildUnlockedFromNet()
    {
        if (Class == null) return;
        Unlocked.Clear();
        int mask = netUnlockedMask.Value;
        for (int i = 0; i < Class.weapons.Length; i++)
            if ((mask & (1 << i)) != 0 && Class.weapons[i].weapon != null) Unlocked.Add(Class.weapons[i].weapon);
        var active = netActiveWeapon.Value >= 0 && netActiveWeapon.Value < Class.weapons.Length ? Class.weapons[netActiveWeapon.Value].weapon : null;
        ActiveIndex = Mathf.Max(0, Unlocked.IndexOf(active));
        weapon.Equip(ActiveWeapon);
    }

    /// Servidor: añade las armas de la clase que ya cumplen su requisito, en el orden de la clase.
    void RefreshUnlocks(bool announce)
    {
        for (int i = 0; i < Class.weapons.Length; i++)
        {
            var unlock = Class.weapons[i];
            if (unlock.weapon == null || Unlocked.Contains(unlock.weapon)) continue;
            if (!unlock.Reached(Kills, MatchManager.Clock)) continue;
            AddUnlocked(unlock.weapon);
            if (announce) ShowToast($"Nueva arma: {unlock.weapon.displayName}");
        }
    }

    void AddUnlocked(WeaponData data)
    {
        Unlocked.Add(data);
        Unlocked.Sort((a, b) => ClassWeaponIndex(a).CompareTo(ClassWeaponIndex(b)));
        ActiveIndex = Unlocked.IndexOf(data);
        weapon.Equip(ActiveWeapon);
        SyncWeaponsToNet();
    }

    int ClassWeaponIndex(WeaponData data) => Array.FindIndex(Class.weapons, w => w.weapon == data);

    void SyncWeaponsToNet()
    {
        int mask = 0;
        foreach (var w in Unlocked) mask |= 1 << ClassWeaponIndex(w);
        netUnlockedMask.Value = mask;
        netActiveWeapon.Value = ClassWeaponIndex(ActiveWeapon);
    }

    void CycleWeapon()
    {
        if (Unlocked.Count < 2) return;
        ActiveIndex = (ActiveIndex + 1) % Unlocked.Count;
        weapon.Equip(ActiveWeapon);
        SyncWeaponsToNet();
    }

    /// Forja (ERS RF-27): canjea runas por la legendaria de la clase, una vez por partida.
    void TryForgeServer()
    {
        var forge = ForgeWeapon;
        if (forge == null || Unlocked.Contains(forge.weapon)) return;
        if (Runes < forge.runeCost)
        {
            ShowToast($"Te faltan {forge.runeCost - Runes} runas para {forge.weapon.displayName}");
            return;
        }
        netRunes.Value -= forge.runeCost;
        AddUnlocked(forge.weapon);
        ShowToast($"Forjada: {forge.weapon.displayName}");
    }

    public void AddRunes(int amount) => netRunes.Value += amount;

    // ---------- Bucle ----------

    void Update()
    {
        if (!IsSpawned) return;
        ToastLeft -= Time.deltaTime;

        Vector2 pos = transform.position;
        if (Time.deltaTime > 0f) Velocity = Vector2.Lerp(Velocity, (pos - lastPos) / Time.deltaTime, 0.3f);
        lastPos = pos;

        bool ended = MatchManager.Instance != null && MatchManager.Instance.Ended;
        if (Input != null) Input.Tick(this);

        // El dueño publica su mira y si ataca; el resto la lee de la red.
        if (IsOwner && Input != null)
        {
            netAim.Value = Input.AimWorld;
            netAttackHeld.Value = Input.AttackHeld && !ended;
            if (!IsServer && !ended) SendOwnerActions();
        }
        Vector2 aimWorld = IsOwner && Input != null ? Input.AimWorld : netAim.Value;
        Vector2 aim = aimWorld - (Vector2)weapon.transform.position;
        if (aim.sqrMagnitude > 0.0001f) AimDir = aim.normalized;
        weapon.Aim(AimDir);
        if (Mathf.Abs(AimDir.x) > 0.05f) bodyRenderer.flipX = AimDir.x < 0f;

        if (IsServer) ServerUpdate(ended);
        else
        {
            Health.ApplyRemote(netHealth.Value, netShield.Value, netDead.Value, netInvulnerable.Value);
            Energy.ApplyRemote(netEnergy.Value);
        }

        UpdateShieldVisual();
        UpdateTeamRing();
        AnimateBody();
    }

    void SendOwnerActions()
    {
        if (Input.SkillPressed) SkillRpc();
        if (Input.SwapPressed) SwapRpc();
        if (Input.ForgePressed) ForgeRpc();
        if (Input.ClassPressed >= 0) ClassRpc(Input.ClassPressed);
    }

    void ServerUpdate(bool ended)
    {
        if (Health.IsDead)
        {
            respawnTimer -= Time.deltaTime;
            netRespawnLeft.Value = Mathf.Max(0f, respawnTimer);
            if (respawnTimer <= 0f && !ended) Respawn();
            SyncStateToNet();
            return;
        }

        if (!ended && Input != null)
        {
            if (Input.ForgePressed) TryForgeServer();
            if (Input.ClassPressed >= 0 && Input.ClassPressed < classes.Length && classes[Input.ClassPressed] != Class)
                ApplyClassServer(classes[Input.ClassPressed]);
            if (Input.AttackHeld && weapon.TryAttack(ownCollider, Energy, this, out float used, out bool special))
            {
                Health.ClearInvulnerable(); // RF-17: la invulnerabilidad de reaparición acaba al atacar.
                AttackFxRpc(used, special);
            }
            if (Input.SwapPressed) CycleWeapon();
            skillCooldown = Mathf.Max(0f, skillCooldown - Time.deltaTime);
            skillTimer = Mathf.Max(0f, skillTimer - Time.deltaTime);
            if (Input.SkillPressed && skillCooldown <= 0f) UseSkill();
            RefreshUnlocks(true);
            PickUpRunes();
            HealInBase();
        }
        SyncStateToNet();
    }

    void SyncStateToNet()
    {
        netHealth.Value = Health.Current;
        netShield.Value = Health.Shield;
        netDead.Value = Health.IsDead;
        netInvulnerable.Value = Health.Invulnerable;
        netEnergy.Value = Mathf.Floor(Energy.Current);
        netSkillActive.Value = skillTimer > 0f;
        netSkillCooldown.Value = Mathf.Ceil(skillCooldown * 10f) / 10f;
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsOwner) return;
        bool ended = MatchManager.Instance != null && MatchManager.Instance.Ended;
        if (netDead.Value || Input == null || ended || Class == null)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }
        float speed = Class.moveSpeed;
        if (SkillActive && Class.skill == ClassSkill.MurallaDeEscudo) speed *= 1f - Class.skillValue;
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Input.Move * speed, acceleration * Time.fixedDeltaTime);

        // ERS RF-32: un rival no puede entrar en la base de otro equipo; se le saca al borde.
        var enemyBase = TeamBase.EnemyBaseAt(rb.position, Team);
        if (enemyBase != null)
        {
            Vector2 outside = enemyBase.PushOut(rb.position);
            rb.position = outside;
            rb.linearVelocity = Vector2.zero;
        }
    }

    /// Servidor: dentro de su base recupera 1 de vida cada 2 s (ERS RF-33).
    void HealInBase()
    {
        if (!TeamBase.InOwnBase(transform.position, Team) || Health.Current >= Health.MaxHealth)
        {
            baseHealTimer = 0f;
            return;
        }
        baseHealTimer += Time.deltaTime;
        if (baseHealTimer < 2f) return;
        baseHealTimer = 0f;
        Health.Heal(1);
    }

    /// Servidor: recoge las runas que toca (ERS RF-20).
    void PickUpRunes()
    {
        foreach (Collider2D col in Physics2D.OverlapCircleAll(transform.position, runePickupRadius))
        {
            if (!col.TryGetComponent(out Rune rune) || !rune.CanBePicked) continue;
            AddRunes(1);
            rune.Collect();
        }
    }

    // ---------- Habilidades ----------

    void UseSkill()
    {
        switch (Class.skill)
        {
            case ClassSkill.MurallaDeEscudo:
                skillTimer = Class.skillDuration;
                break;
            case ClassSkill.Parpadeo:
                Blink(Class.skillValue);
                break;
        }
        skillCooldown = Class.skillCooldown;
    }

    /// Muralla de escudo: bloquea lo que llega de frente, en un cono de unos 130 grados.
    bool IsBlocked(Vector2 incomingDirection) =>
        skillTimer > 0f && Class.skill == ClassSkill.MurallaDeEscudo && Vector2.Dot(-incomingDirection, AimDir) > 0.4f;

    /// Parpadeo: el servidor calcula el destino (se para antes de muros) y se lo manda al dueño.
    void Blink(float distance)
    {
        Vector2 from = transform.position;
        float travel = distance;
        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(from, 0.3f, AimDir, distance))
        {
            if (hit.collider == ownCollider || hit.collider.isTrigger) continue;
            travel = Mathf.Max(0f, hit.distance - 0.05f);
            break;
        }
        Vector2 to = from + AimDir * travel;
        if (blinkEffect != null)
        {
            Instantiate(blinkEffect, from, Quaternion.identity);
            Instantiate(blinkEffect, to, Quaternion.identity);
        }
        BlinkFxRpc(from, to);
        MoveTo(to);
    }

    /// Equipos: anillo azul o rojo según el equipo. Todos contra todos: dorado el propio, blanco el resto.
    void UpdateTeamRing()
    {
        if (teamRing == null) return;
        var m = MatchManager.Instance;
        teamRing.enabled = !netDead.Value;
        if (m != null && m.IsTeamMode) teamRing.color = MatchManager.TeamColors[Mathf.Clamp(Team, 0, 1)];
        else teamRing.color = this == Local ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 1f, 1f, 0.45f);
    }

    void UpdateShieldVisual()
    {
        bool on = SkillActive && Class != null && Class.skill == ClassSkill.MurallaDeEscudo && !netDead.Value;
        shieldVisual.enabled = on;
        if (!on) return;
        shieldVisual.transform.localPosition = (Vector3)(AimDir * 0.55f) + new Vector3(0f, -0.1f, 0f);
        shieldVisual.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(AimDir.y, AimDir.x) * Mathf.Rad2Deg);
    }

    // ---------- Bajas, muerte y reaparición (servidor) ----------

    void OnDiedServer(HeroController killer)
    {
        netDeaths.Value++;
        if (killer != null && killer != this) killer.netKills.Value++;

        // ERS 2.3: suelta un porcentaje de sus runas que sube con el tramo de la partida.
        if (MatchManager.Instance != null && Runes > 0)
        {
            int carried = Runes;
            int drop = MatchManager.Instance.RunesToDrop(carried);
            netRunes.Value -= drop;
            if (RuneSpawner.Instance != null) RuneSpawner.Instance.Drop(transform.position, drop);
            RunesDropped?.Invoke(this, carried, drop);
        }

        respawnTimer = respawnDelay;
        skillTimer = 0f;
        SyncStateToNet();
        KillHappened?.Invoke(killer, this);
        KillFeedRpc(killer != null ? new NetworkObjectReference(killer.NetworkObject) : default, killer != null);
    }

    void Respawn()
    {
        Vector2 point = SpawnPoint.PickFor(this);
        Health.ResetFull();
        Energy.Refill();
        Health.SetInvulnerable(spawnInvulnerability);
        MoveTo(point);
        SyncStateToNet();
    }

    /// Coloca al héroe: si el servidor es el dueño lo hace él; si no, se lo pide al dueño.
    public void MoveTo(Vector2 position)
    {
        if (IsOwner) TeleportLocal(position);
        else TeleportRpc(position);
    }

    void TeleportLocal(Vector2 position)
    {
        rb.position = position;
        rb.linearVelocity = Vector2.zero;
        transform.position = position;
        if (netTransform != null && netTransform.IsSpawned) netTransform.Teleport(position, transform.rotation, transform.localScale);
    }

    /// Al morir se ocultan arma, escudo y colisión; el cuerpo sigue visible para la animación de muerte
    /// (si la clase la tiene) y se oculta al terminarla.
    void SetVisible(bool visible)
    {
        bool deathAnim = !visible && Class != null && Class.deathFrames != null && Class.deathFrames.Length > 0;
        body.gameObject.SetActive(visible || deathAnim);
        deathTimer = visible ? -1f : 0f;
        weapon.gameObject.SetActive(visible);
        shieldVisual.enabled = false;
        ownCollider.enabled = visible;
    }

    void ShowToast(string text)
    {
        if (IsServer && !IsOwner && !isBot) ToastRpc(text);
        Toast = text;
        ToastLeft = 2.5f;
    }

    void ShakeIfLocal(float amount)
    {
        if (camFollow != null && camFollow.Target == transform) camFollow.Shake(amount);
    }

    /// Saltitos de 1 píxel al andar y parpadeo mientras es invulnerable.
    void AnimateBody()
    {
        if (Class == null) return;
        if (Class.HasFrames)
        {
            AnimateFrames();
            return;
        }
        float speed01 = Mathf.Clamp01(Velocity.magnitude / Class.moveSpeed);
        bobTime = speed01 > 0.1f ? bobTime + Time.deltaTime * 14f : 0f;
        float hop = Mathf.Abs(Mathf.Sin(bobTime));
        body.localPosition = new Vector3(0f, hop * 0.125f * speed01, 0f);
        float squash = 1f - (1f - hop) * 0.08f * speed01;
        body.localScale = new Vector3(2f - squash, squash, 1f);

        float alpha = Health.Invulnerable && Mathf.Repeat(Time.time * 12f, 1f) < 0.5f ? 0.35f : 1f;
        bodyRenderer.color = new Color(1f, 1f, 1f, alpha);
    }

    /// Fotogramas: muerte (una vez), daño (0,25 s), andar a 10 por segundo, reposo a 5 por segundo.
    /// Los pies se apoyan a la altura de la colisión.
    void AnimateFrames()
    {
        animTime += Time.deltaTime;
        hurtTimer -= Time.deltaTime;
        Sprite frame;
        if (deathTimer >= 0f)
        {
            deathTimer += Time.deltaTime;
            int i = Mathf.FloorToInt(deathTimer * 9f);
            if (i >= Class.deathFrames.Length + 3)
            {
                body.gameObject.SetActive(false);
                return;
            }
            frame = Class.deathFrames[Mathf.Min(i, Class.deathFrames.Length - 1)];
        }
        else if (hurtTimer > 0f && Class.hurtFrames != null && Class.hurtFrames.Length > 0)
        {
            frame = Class.hurtFrames[Mathf.Min(Class.hurtFrames.Length - 1, Mathf.FloorToInt((0.25f - hurtTimer) * 8f))];
        }
        else if (Velocity.magnitude > 0.6f && Class.walkFrames != null && Class.walkFrames.Length > 0)
        {
            frame = Class.walkFrames[Mathf.FloorToInt(animTime * 10f) % Class.walkFrames.Length];
        }
        else
        {
            frame = Class.idleFrames[Mathf.FloorToInt(animTime * 5f) % Class.idleFrames.Length];
        }
        bodyRenderer.sprite = frame;
        // Lienzo con los pies a 1 píxel del borde inferior: se sube para que pisen en y = -0,5.
        float halfHeight = frame.rect.height / frame.pixelsPerUnit / 2f;
        body.localPosition = new Vector3(0f, halfHeight - 1f / frame.pixelsPerUnit - 0.5f, 0f);
        body.localScale = Vector3.one;

        float alpha = Health.Invulnerable && deathTimer < 0f && Mathf.Repeat(Time.time * 12f, 1f) < 0.5f ? 0.35f : 1f;
        bodyRenderer.color = new Color(1f, 1f, 1f, alpha);
    }

    // ---------- RPC ----------

    [Rpc(SendTo.Server)] void SkillRpc() => proxy.QueueSkill();
    [Rpc(SendTo.Server)] void SwapRpc() => proxy.QueueSwap();
    [Rpc(SendTo.Server)] void ForgeRpc() => proxy.QueueForge();
    [Rpc(SendTo.Server)] void ClassRpc(int index) => proxy.QueueClass(index);

    [Rpc(SendTo.NotServer)]
    void AttackFxRpc(float usedAngle, bool special) => weapon.PlayRemote(ownCollider, usedAngle, special);

    [Rpc(SendTo.NotServer)]
    void BlinkFxRpc(Vector2 from, Vector2 to)
    {
        if (blinkEffect == null) return;
        Instantiate(blinkEffect, from, Quaternion.identity);
        Instantiate(blinkEffect, to, Quaternion.identity);
    }

    [Rpc(SendTo.Owner)]
    void TeleportRpc(Vector2 position) => TeleportLocal(position);

    [Rpc(SendTo.Owner)]
    void ToastRpc(FixedString128Bytes text)
    {
        Toast = text.ToString();
        ToastLeft = 2.5f;
    }

    [Rpc(SendTo.NotServer)]
    void KillFeedRpc(NetworkObjectReference killerRef, bool hasKiller)
    {
        HeroController killer = null;
        if (hasKiller && killerRef.TryGet(out NetworkObject obj)) killer = obj.GetComponent<HeroController>();
        KillHappened?.Invoke(killer, this);
    }
}
