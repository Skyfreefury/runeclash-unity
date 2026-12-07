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
[RequireComponent(typeof(StatusEffects))]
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

    /// Servidor: veces que se usa cada habilidad en la partida (lo escribe la prueba automática).
    public static readonly Dictionary<string, int> UseCounts = new();
    public static void CountUse(string what) => UseCounts[what] = UseCounts.TryGetValue(what, out int n) ? n + 1 : 1;
    public static event Action<HeroController> LocalChanged;
    /// Racha: un héroe llega a 3 bajas sin morir (true) o alguien corta su racha (false, con quién la cortó).
    public static event Action<HeroController, bool, HeroController> StreakChanged;
    /// Bajas seguidas sin morir para entrar en racha.
    public const int StreakKills = 3;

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
    readonly NetworkVariable<int> netStreak = new();
    readonly NetworkVariable<int> netBonus = new();
    readonly NetworkVariable<int> netRunes = new();
    readonly NetworkVariable<int> netHealth = new();
    readonly NetworkVariable<int> netShield = new();
    readonly NetworkVariable<float> netEnergy = new();
    readonly NetworkVariable<bool> netDead = new();
    readonly NetworkVariable<bool> netInvulnerable = new();
    readonly NetworkVariable<bool> netSkillActive = new();
    readonly NetworkVariable<float> netSkillCooldown = new();
    readonly NetworkVariable<float> netQuickCooldown = new();
    readonly NetworkVariable<float> netExtraCooldown = new();
    readonly NetworkVariable<float> netRespawnLeft = new();
    readonly NetworkVariable<int> netUnlockedMask = new();
    readonly NetworkVariable<int> netActiveWeapon = new();
    readonly NetworkVariable<ulong> netUpgrades = new();
    readonly NetworkVariable<int> netShards = new();
    /// Mejoras para elegir: 3 tipos de 4 bits; bit 12 activo si hay elección pendiente.
    readonly NetworkVariable<int> netChoices = new();
    /// Velocidad final (mejoras, muralla, aturdido o cepo). La lee el dueño al moverse.
    readonly NetworkVariable<float> netMoveScale = new(1f);
    /// Pasiva Rastro de la Cazadora: el rival dañado sale en su minimapa 3 s.
    readonly NetworkVariable<bool> netTracked = new();
    /// Esquiva (Shift): recarga y si está esquivando (las balas le atraviesan).
    readonly NetworkVariable<float> netDodgeCooldown = new();
    readonly NetworkVariable<bool> netDodging = new();
    /// Disparo letal de la Cazadora: carga de 0 a 1 mientras apunta.
    readonly NetworkVariable<float> netLethalCharge = new();
    readonly NetworkVariable<float> netBowCharge = new();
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
    /// Bajas seguidas sin morir.
    public int Streak => netStreak.Value;
    public bool OnStreak => netStreak.Value >= StreakKills;
    public int Runes => netRunes.Value;
    /// Puntos (ERS 2.2): 3 por baja más 1 por runa que lleva encima.
    public int Score => Kills * MatchManager.PointsPerKill + Runes + netBonus.Value;
    public WeaponUnlock ForgeWeapon => Class != null ? Array.Find(Class.weapons, w => w.IsForge && w.weapon != null) : null;
    public bool CanForge => ForgeWeapon != null && !Unlocked.Contains(ForgeWeapon.weapon) && Runes >= ForgeWeapon.runeCost;
    public float SkillCooldownLeft => netSkillCooldown.Value;
    public float QuickCooldownLeft => netQuickCooldown.Value;
    public float ExtraCooldownLeft => netExtraCooldown.Value;
    public bool SkillActive => netSkillActive.Value;
    public float DodgeCooldownLeft => netDodgeCooldown.Value;
    public bool Dodging => netDodging.Value;
    public float LethalCharge01 => netLethalCharge.Value;
    /// Carga del arco (0 a 1), para la barra de carga de la interfaz.
    public float BowCharge01 => netBowCharge.Value;
    /// Segundos de recarga de la esquiva.
    public const float DodgeCooldown = 4f;
    /// Muralla de escudo: devuelve las balas que llegan de frente (lo consultan también los clientes).
    public bool ReflectsFrom(Vector2 incoming) =>
        SkillActive && Class != null && Class.skill == ClassSkill.MurallaDeEscudo && Vector2.Dot(-incoming, AimDir) > 0.4f;
    public float RespawnLeft => netRespawnLeft.Value;
    public StatusEffects Status { get; private set; }
    public bool Tracked => netTracked.Value;
    /// Servidor: cliente del jugador humano que lleva este héroe (para el relevo por bot, RF-54).
    public ulong HumanClientId { get; set; } = ulong.MaxValue;
    public UpgradeSet Upgrades => new(netUpgrades.Value);
    public int Shards => netShards.Value;
    /// Nivel (ERS RF-22): 1 más cada 5 esquirlas, hasta 6.
    public int Level => Mathf.Min(UpgradeSet.MaxLevel, netShards.Value / UpgradeSet.ShardsPerLevel);
    public bool HasChoice => (netChoices.Value & (1 << 12)) != 0;
    public UpgradeKind Choice(int i) => (UpgradeKind)((netChoices.Value >> (i * 4)) & 0xF);
    /// Sombra de la Pícara activa.
    public bool IsHidden => SkillActive && Class != null && Class.skill == ClassSkill.Sombra;
    /// Druida en forma de oso: sin arma, zarpazos delante y fotogramas de oso.
    public bool IsBear => SkillActive && Class != null && Class.skill == ClassSkill.FormaOso;
    /// Oculto para quien mira desde este ordenador (los aliados y él mismo lo ven medio transparente).
    public bool HiddenFromLocal => IsHidden && !(Local == this || (Local != null && MatchManager.Instance != null && MatchManager.Instance.IsTeamMode && Local.Team == Team));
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
    /// Andar: fase del ciclo (avanza con la distancia recorrida), última pisada y aplastado al arrancar o frenar.
    float walkPhase;
    int lastStep = -1;
    float squash;
    bool wasWalking;
    float hurtTimer;
    float deathTimer = -1f;
    float baseHealTimer;
    float drainTimer;
    float stealthStrikeUntil;
    float quickCooldown;
    float extraCooldown;
    float speedBuffLeft;
    float rateBuffLeft;
    int poisonCharges;
    readonly List<(float time, Vector2 at)> grenades = new();
    float dodgeCooldown;
    float dodgeTimer;
    float dodgeAnim;
    float swipeAnim;
    bool wasDodging;
    bool dodgeRolled;
    float lethalTimer;
    float iaidoTimer;
    float parryTimer;
    bool parryCountered;
    int stormTicks;
    float stormTimer;
    float regenLeft;
    float regenTimer;
    float sapTimer;
    float bearSwipeTimer;
    const float LethalChargeTime = 1.2f;
    const float IaidoWindup = 0.3f;
    /// Cargando el Disparo letal o preparando el Iaido: no ataca con el arma.
    bool Busy => lethalTimer > 0f || iaidoTimer > 0f;
    int pendingLevels;
    int levelsGranted;
    float trackedTimer;
    int lastTotal = -1;
    bool lastDead;
    Vector2 lastPos;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        ownCollider = GetComponent<Collider2D>();
        netTransform = GetComponent<NetworkTransform>();
        Health = GetComponent<Health>();
        Energy = GetComponent<Energy>();
        Status = GetComponent<StatusEffects>();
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
        netDead.OnValueChanged += (_, dead) =>
        {
            SetVisible(!dead);
            if (dead) Sfx.Play("death", transform.position);
        };
        netChoices.OnValueChanged += (_, v) =>
        {
            if (this == Local && (v & (1 << 12)) != 0) Sfx.Play("levelup", 0.9f, 0f);
        };
        netHealth.OnValueChanged += (oldV, newV) =>
        {
            if (newV >= oldV) return;
            ShakeIfLocal(0.12f);
            hurtTimer = 0.25f;
            if (this == Local) Sfx.Play("hurt", 0.8f);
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
        var up = Upgrades;
        Health.Configure(data.maxHealth + up.BonusHealth, data.maxShield + up.BonusShield);
        Energy.Configure(Mathf.RoundToInt(data.maxEnergy * up.EnergyScale), data.energyRegenPerSecond);
        Unlocked.Clear();
        ActiveIndex = 0;
        RefreshUnlocks(false);
        skillCooldown = 0f;
        skillTimer = 0f;
        quickCooldown = extraCooldown = 0f;
        speedBuffLeft = rateBuffLeft = 0f;
        poisonCharges = 0;
        grenades.Clear();
        dodgeCooldown = dodgeTimer = lethalTimer = iaidoTimer = parryTimer = 0f;
        stormTicks = 0;
        regenLeft = 0f;
        ShowToast(data.displayName);
    }

    void ApplyClassVisual(int index)
    {
        Class = classes[Mathf.Clamp(index, 0, classes.Length - 1)];
        bodyRenderer.sprite = Class.body;
        var up = Upgrades;
        Health.Configure(Class.maxHealth + up.BonusHealth, Class.maxShield + up.BonusShield);
        Energy.Configure(Mathf.RoundToInt(Class.maxEnergy * up.EnergyScale), Class.energyRegenPerSecond);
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
        // Un solo arma: la nueva sustituye a la anterior; se lleva siempre la mejor desbloqueada.
        ActiveIndex = Unlocked.Count - 1;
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

    // ---------- Esquirlas y mejoras (ERS RF-21 a RF-23) ----------

    /// Servidor: suma una esquirla; cada 5 sube un nivel (máximo 6) y ofrece 3 mejoras al azar.
    public void AddShard()
    {
        if (Level >= UpgradeSet.MaxLevel) return;
        netShards.Value++;
        while (levelsGranted < Level)
        {
            levelsGranted++;
            pendingLevels++;
        }
        if (!HasChoice && pendingLevels > 0) OfferChoices();
    }

    void OfferChoices()
    {
        var pool = new List<int>();
        for (int i = 0; i < UpgradeSet.Count; i++) pool.Add(i);
        int packed = 1 << 12;
        for (int i = 0; i < 3; i++)
        {
            int j = UnityEngine.Random.Range(i, pool.Count);
            (pool[i], pool[j]) = (pool[j], pool[i]);
            packed |= pool[i] << (i * 4);
        }
        netChoices.Value = packed;
        ShowToast($"Nivel {Level}: elige mejora con 1, 2 o 3");
    }

    void ChooseUpgrade(int index)
    {
        if (!HasChoice || index < 0 || index > 2) return;
        var kind = Choice(index);
        var set = Upgrades;
        set.Add(kind);
        netUpgrades.Value = set.Packed;
        netChoices.Value = 0;
        pendingLevels--;
        ApplyUpgradeStats();
        ShowToast($"Mejora: {UpgradeSet.Name(kind)}");
        if (pendingLevels > 0) OfferChoices();
    }

    /// Recalcula vida, escudo y energía máximos con las mejoras sin rellenar.
    void ApplyUpgradeStats()
    {
        var up = Upgrades;
        Health.SetMax(Class.maxHealth + up.BonusHealth, Class.maxShield + up.BonusShield);
        Energy.SetMax(Mathf.RoundToInt(Class.maxEnergy * up.EnergyScale), Class.energyRegenPerSecond);
    }

    public void ResetSkillCooldown() => skillCooldown = 0f;

    /// Combat lo llama en cada golpe: el primero tras salir de las sombras hace el doble.
    public bool ConsumeStealthStrike()
    {
        if (Time.time > stealthStrikeUntil) return false;
        stealthStrikeUntil = 0f;
        return true;
    }

    /// Al empezar partida: sin esquirlas ni mejoras.
    public void ResetProgressServer()
    {
        netShards.Value = 0;
        netUpgrades.Value = 0;
        netChoices.Value = 0;
        pendingLevels = 0;
        levelsGranted = 0;
    }

    // ---------- Bucle ----------

    void Update()
    {
        if (!IsSpawned) return;
        ToastLeft -= Time.deltaTime;

        Vector2 pos = transform.position;
        if (Time.deltaTime > 0f) Velocity = Vector2.Lerp(Velocity, (pos - lastPos) / Time.deltaTime, 0.3f);
        lastPos = pos;

        bool ended = MatchManager.Instance != null && MatchManager.Instance.Ended;
        weapon.Mods = Upgrades;
        if (!IsServer && Class != null)
        {
            // Los máximos de vida y escudo con mejoras también en los clientes (barras de la interfaz).
            var up = Upgrades;
            if (Health.MaxHealth != Class.maxHealth + up.BonusHealth || Health.MaxShield != Class.maxShield + up.BonusShield)
                Health.Configure(Class.maxHealth + up.BonusHealth, Class.maxShield + up.BonusShield);
        }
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
        TrackDamageNumbers();
    }

    /// Números de daño y cura: salen de la suma de vida y escudo, en todos los ordenadores.
    void TrackDamageNumbers()
    {
        int total = netHealth.Value + netShield.Value;
        bool dead = netDead.Value;
        if (lastTotal >= 0 && !dead && !lastDead && total != lastTotal && !HiddenFromLocal)
            DamageNumbers.Add(transform.position, Mathf.Abs(total - lastTotal), total > lastTotal, this == Local);
        lastTotal = total;
        lastDead = dead;
    }

    /// Servidor: marca al rival para el minimapa de la Cazadora.
    public void MarkTracked(float seconds) => trackedTimer = Mathf.Max(trackedTimer, seconds);

    /// Relevo por bot (ERS RF-54): el bot que sustituye a un jugador desconectado se queda con sus puntos,
    /// runas, armas, esquirlas y mejoras, y aparece donde estaba.
    public void TakeOverFrom(HeroController old)
    {
        netKills.Value = old.Kills;
        netDeaths.Value = old.Deaths;
        netBonus.Value = old.netBonus.Value;
        netRunes.Value = old.Runes;
        netShards.Value = old.Shards;
        netUpgrades.Value = old.netUpgrades.Value;
        levelsGranted = old.levelsGranted;
        pendingLevels = old.pendingLevels;
        if (pendingLevels > 0) OfferChoices();
        foreach (var w in old.Unlocked)
            if (!Unlocked.Contains(w)) Unlocked.Add(w);
        Unlocked.Sort((a, b) => ClassWeaponIndex(a).CompareTo(ClassWeaponIndex(b)));
        ActiveIndex = Unlocked.Count - 1;
        weapon.Equip(ActiveWeapon);
        SyncWeaponsToNet();
        ApplyUpgradeStats();
        Health.ResetFull();
        if (old.IsAlive) MoveTo(old.transform.position);
    }

    void SendOwnerActions()
    {
        if (Input.SkillPressed) SkillRpc();
        if (Input.QuickPressed) QuickRpc();
        if (Input.ExtraPressed) ExtraRpc();
        if (Input.ForgePressed) ForgeRpc();
        if (Input.DodgePressed) DodgeRpc();
        if (Input.ClassPressed >= 0) ClassRpc(Input.ClassPressed);
        if (Input.ChoicePressed >= 0) ChoiceRpc(Input.ChoicePressed);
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
            if (Input.ChoicePressed >= 0) ChooseUpgrade(Input.ChoicePressed);
            bearSwipeTimer = Mathf.Max(0f, bearSwipeTimer - Time.deltaTime);
            if (IsBear)
            {
                if (!Status.Stunned && Input.AttackHeld && bearSwipeTimer <= 0f) BearSwipe();
            }
            else if (!Status.Stunned && weapon.TryAttack(Input.AttackHeld && !Busy, ownCollider, Energy, this, out float used, out bool special, out int _))
            {
                Health.ClearInvulnerable(); // RF-17: la invulnerabilidad de reaparición acaba al atacar.
                if (IsHidden)
                {
                    // Salir de las sombras atacando: el primer golpe en 1,5 s hace el doble.
                    skillTimer = 0f;
                    stealthStrikeUntil = Time.time + 1.5f;
                }
                AttackFxRpc(used, special);
            }
            skillCooldown = Mathf.Max(0f, skillCooldown - Time.deltaTime);
            quickCooldown = Mathf.Max(0f, quickCooldown - Time.deltaTime);
            extraCooldown = Mathf.Max(0f, extraCooldown - Time.deltaTime);
            if (Input.QuickPressed && quickCooldown <= 0f && !Status.Stunned && UseMini(Class.quick, true))
                quickCooldown = Class.quick.cooldown * Upgrades.CooldownScale;
            if (Input.ExtraPressed && extraCooldown <= 0f && !Status.Stunned && UseMini(Class.extra, false))
                extraCooldown = Class.extra.cooldown * Upgrades.CooldownScale;
            dodgeCooldown = Mathf.Max(0f, dodgeCooldown - Time.deltaTime);
            dodgeTimer = Mathf.Max(0f, dodgeTimer - Time.deltaTime);
            if (Input.DodgePressed && dodgeCooldown <= 0f && Status.CanMove && !Busy) DodgeServer();
            TickMiniEffects();
            TickChannels();
            skillTimer = Mathf.Max(0f, skillTimer - Time.deltaTime);
            if (Input.SkillPressed && skillCooldown <= 0f && !Status.Stunned) UseSkill();
            if (skillTimer > 0f && Class.skill == ClassSkill.DrenarVida) DrainTick();
            RefreshUnlocks(true);
            PickUpRunes();
            HealInBase();
            UpdateAura();
        }
        if (trackedTimer > 0f) trackedTimer -= Time.deltaTime;
        netTracked.Value = trackedTimer > 0f;
        float move = Upgrades.SpeedScale;
        if (!Status.CanMove) move = 0f;
        else if (skillTimer > 0f && Class.skill == ClassSkill.MurallaDeEscudo) move *= 1f - Class.skillValue;
        if (speedBuffLeft > 0f) move *= 1.25f;
        if (lethalTimer > 0f) move *= 0.5f;
        if (iaidoTimer > 0f) move = 0f;
        if (IsBear) move *= 1.1f;
        move *= Status.SlowScale;
        netMoveScale.Value = move;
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
        netQuickCooldown.Value = Mathf.Ceil(quickCooldown * 10f) / 10f;
        netExtraCooldown.Value = Mathf.Ceil(extraCooldown * 10f) / 10f;
        netDodgeCooldown.Value = Mathf.Ceil(dodgeCooldown * 10f) / 10f;
        netDodging.Value = dodgeTimer > 0f;
        netBowCharge.Value = Mathf.Round(weapon.Charge01 * 20f) / 20f;
        netLethalCharge.Value = lethalTimer > 0f ? Mathf.Round((1f - lethalTimer / LethalChargeTime) * 20f) / 20f : 0f;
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
        float speed = Class.moveSpeed * netMoveScale.Value;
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

    /// Servidor: recoge las runas, esquirlas y orbes que toca (ERS RF-20, RF-25). El imán dobla el radio.
    void PickUpRunes()
    {
        float radius = runePickupRadius * Upgrades.MagnetScale;
        foreach (Collider2D col in Physics2D.OverlapCircleAll(transform.position, radius))
        {
            if (col.TryGetComponent(out Rune rune) && rune.CanBePicked)
            {
                AddRunes(1);
                rune.Collect();
            }
            else if (col.TryGetComponent(out Pickup item) && item.CanBePicked)
            {
                switch (item.Kind)
                {
                    case PickupKind.Esquirla:
                        if (Level >= UpgradeSet.MaxLevel) continue;
                        AddShard();
                        break;
                    case PickupKind.OrbeVida:
                        Health.Heal(2);
                        break;
                    case PickupKind.OrbeEnergia:
                        // Pasiva del Ingeniero (Chatarrero): el doble de energía.
                        Energy.Add(Class.skill == ClassSkill.Torreta ? 40f : 20f);
                        break;
                }
                item.Collect();
            }
        }
    }

    /// Pasiva de la Paladina (Aura): los aliados a menos de 4 casillas recargan el escudo un 50% antes.
    void UpdateAura()
    {
        float scale = 1f;
        foreach (var h in All)
        {
            if (h == this || h.Team != Team || !h.IsAlive || h.Class == null || h.Class.skill != ClassSkill.MartilloSagrado) continue;
            if (Vector2.Distance(h.transform.position, transform.position) < 4f) { scale = 0.5f; break; }
        }
        Health.ShieldDelayScale = scale;
    }

    // ---------- Habilidades ----------

    void UseSkill()
    {
        CountUse(Class.skill.ToString());
        Sfx.Play("skill", transform.position, 0.8f);
        SkillSoundRpc();
        switch (Class.skill)
        {
            case ClassSkill.MurallaDeEscudo:
                skillTimer = Class.skillDuration;
                break;
            case ClassSkill.Parpadeo:
                Blink(Class.skillValue);
                break;
            case ClassSkill.Consagracion:
                if (Class.skillPrefab != null) SkillZone.SpawnServer(Class.skillPrefab.GetComponent<SkillZone>(), transform.position, this);
                break;
            case ClassSkill.Sombra:
                skillTimer = Class.skillDuration;
                PlaySkillFx(transform.position);
                break;
            case ClassSkill.Cepo:
                if (Class.skillPrefab != null) Trap.SpawnServer(Class.skillPrefab.GetComponent<Trap>(), (Vector2)transform.position + new Vector2(0f, -0.3f), this);
                break;
            case ClassSkill.DrenarVida:
                skillTimer = Class.skillDuration;
                drainTimer = 0f;
                break;
            case ClassSkill.Egida:
                CastAegis();
                break;
            case ClassSkill.MartilloSagrado:
                Bullet.Area(transform.position, Class.skillValue, new HitPayload { Damage = 2, StunSeconds = 0.5f, Scaled = true }, this);
                if (Class.skillEffect != null) Instantiate(Class.skillEffect, transform.position, Quaternion.identity);
                SkillFxRpc(transform.position);
                ShakeIfLocal(0.2f);
                break;
            case ClassSkill.TormentaAcero:
                skillTimer = Class.skillDuration;
                stormTicks = 6;
                stormTimer = 0f;
                break;
            case ClassSkill.Furia:
            case ClassSkill.RafagaPunos:
                skillTimer = Class.skillDuration;
                PlaySkillFx(transform.position);
                break;
            case ClassSkill.FormaOso:
                skillTimer = Class.skillDuration;
                Health.AddOvershield(Mathf.RoundToInt(Class.skillValue));
                SkillFxRpc(transform.position);
                if (Class.skillEffect != null) Instantiate(Class.skillEffect, transform.position, Quaternion.identity);
                break;
            case ClassSkill.AlzarMuertos:
                SummonSkeletons(Class.skillPrefab, 3, Class.skillDuration, transform.position);
                break;
            case ClassSkill.TotemCuracion:
                if (Class.skillPrefab != null && Class.skillPrefab.TryGetComponent(out Totem healTotem))
                    Totem.SpawnServer(healTotem, FreeSpotNear((Vector2)transform.position + AimDir * 0.8f), this, Class.skillDuration);
                break;
            case ClassSkill.Torreta:
                if (Class.skillPrefab != null)
                {
                    Vector2 at = (Vector2)transform.position + AimDir * 0.9f;
                    if (GridNav.Instance != null && !GridNav.Instance.IsWalkable(at)) at = transform.position;
                    EngineerTurret.SpawnServer(Class.skillPrefab.GetComponent<EngineerTurret>(), at, this, Class.skillDuration);
                }
                break;
        }
        skillCooldown = Class.skillCooldown * Upgrades.CooldownScale;
    }

    /// Drenar vida: cada 0,5 s roba 1 de vida al rival visible más cercano a la mira, dentro del alcance.
    void DrainTick()
    {
        drainTimer -= Time.deltaTime;
        if (drainTimer > 0f) return;
        drainTimer = 0.5f;
        HeroController best = null;
        float bestScore = float.MaxValue;
        foreach (var h in All)
        {
            if (!IsEnemy(h) || !h.IsAlive || h.IsHidden) continue;
            Vector2 to = h.transform.position - transform.position;
            if (to.magnitude > Class.skillValue) continue;
            if (GridNav.Instance != null && !GridNav.Instance.HasLineOfSight(transform.position, h.transform.position)) continue;
            float score = to.magnitude * (2f - Vector2.Dot(to.normalized, AimDir));
            if (score < bestScore) { bestScore = score; best = h; }
        }
        if (best == null) return;
        if (Combat.Hit(best.GetComponent<Collider2D>(), HitPayload.Plain(1), (best.transform.position - transform.position).normalized, this))
            Health.Heal(1);
        SkillFxRpc(best.transform.position);
        if (Class.skillEffect != null) Instantiate(Class.skillEffect, best.transform.position, Quaternion.identity);
    }

    /// Égida: escudo extra sobre el aliado más cercano a la mira (a menos de 6 casillas) o sobre sí mismo.
    void CastAegis()
    {
        HeroController target = this;
        Vector2 aimPoint = (Vector2)transform.position + AimDir * 3f;
        float best = 2.5f;
        foreach (var h in All)
        {
            if (h == this || h.Team != Team || !h.IsAlive) continue;
            if (Vector2.Distance(h.transform.position, transform.position) > 6f) continue;
            float d = Vector2.Distance(h.transform.position, aimPoint);
            if (d < best) { best = d; target = h; }
        }
        target.Health.AddOvershield(Mathf.RoundToInt(Class.skillValue));
        SkillFxRpc(target.transform.position);
        if (Class.skillEffect != null) Instantiate(Class.skillEffect, target.transform.position, Quaternion.identity);
    }

    /// Muralla de escudo: bloquea lo que llega de frente, en un cono de unos 130 grados.
    /// Parada del Samurái: bloquea todo durante 0,5 s y contraataca una vez al que le golpeó, si está a 3,5 casillas.
    bool IsBlocked(Vector2 incomingDirection, HeroController attacker)
    {
        if (skillTimer > 0f && Class.skill == ClassSkill.MurallaDeEscudo && Vector2.Dot(-incomingDirection, AimDir) > 0.4f) return true;
        if (parryTimer <= 0f) return false;
        if (!parryCountered && attacker != null && attacker != this && attacker.IsAlive
            && Vector2.Distance(attacker.transform.position, transform.position) < 3.5f)
        {
            parryCountered = true;
            CountUse("ParadaContraataque");
            Vector2 dir = (attacker.transform.position - transform.position).normalized;
            Combat.Hit(attacker.GetComponent<Collider2D>(), new HitPayload { Damage = 3, Scaled = true }, dir, this);
            var m = MiniOf(MiniSkill.Parada);
            if (m != null && m.effect != null)
            {
                Instantiate(m.effect, attacker.transform.position, Quaternion.identity);
                MiniFxRpc(m == Class.quick, attacker.transform.position);
            }
        }
        Sfx.Play("deflect", transform.position, 0.9f);
        return true;
    }

    MiniSkillData MiniOf(MiniSkill kind) =>
        Class == null ? null : Class.quick.kind == kind ? Class.quick : Class.extra.kind == kind ? Class.extra : null;

    /// Esquiva: voltereta hacia donde se mueve (cuerpo a cuerpo) o salto hacia atrás (distancia).
    /// Durante 0,3 s las balas le atraviesan.
    void DodgeServer()
    {
        Vector2 dir;
        if (Class.rollDodge) dir = Input.Move.sqrMagnitude > 0.01f ? Input.Move.normalized : AimDir;
        else dir = -AimDir;
        Dash(dir, 2.5f, false);
        dodgeTimer = 0.3f;
        CountUse(Class.rollDodge ? "Rodar" : "SaltoAtras");
        // Pasiva del Monje (Serenidad): la esquiva recarga en la mitad de tiempo.
        dodgeCooldown = DodgeCooldown * Upgrades.CooldownScale * (Class.skill == ClassSkill.RafagaPunos ? 0.5f : 1f);
        Sfx.Play("skill", transform.position, 0.5f);
        SkillSoundRpc();
    }

    /// Servidor: carga del Disparo letal, preparación del Iaido, Parada y tajos de la Tormenta de acero.
    void TickChannels()
    {
        parryTimer = Mathf.Max(0f, parryTimer - Time.deltaTime);
        if (lethalTimer > 0f)
        {
            if (Status.Stunned) lethalTimer = 0f;
            else
            {
                lethalTimer -= Time.deltaTime;
                if (lethalTimer <= 0f)
                {
                    var m = MiniOf(MiniSkill.DisparoLetal);
                    if (m != null) FireSkillShot(m, AimDir, 30f, new BulletSpec { Hit = HitPayload.Plain(5), Lethal = true });
                    CountUse("DisparoLetalSuelta");
                    ShakeIfLocal(0.15f);
                }
            }
        }
        if (iaidoTimer > 0f)
        {
            if (Status.Stunned) iaidoTimer = 0f;
            else
            {
                iaidoTimer -= Time.deltaTime;
                if (iaidoTimer <= 0f) IaidoStrike();
            }
        }
        if (stormTicks > 0)
        {
            stormTimer -= Time.deltaTime;
            if (stormTimer <= 0f)
            {
                stormTimer = 0.2f;
                stormTicks--;
                Bullet.Area(transform.position, Class.skillValue, new HitPayload { Damage = 1, Scaled = true }, this);
                if (Class.skillEffect != null) Instantiate(Class.skillEffect, transform.position, Quaternion.Euler(0f, 0f, stormTicks * 72f));
                SkillFxRpc(transform.position);
                Sfx.Play("skill", transform.position, 0.5f);
            }
        }
    }

    /// Iaido: sale disparado 4 casillas en línea y hace 3 a todos los rivales que cruza.
    void IaidoStrike()
    {
        Vector2 from = transform.position;
        Vector2 to = Dash(AimDir, 4f, false);
        Vector2 seg = to - from;
        foreach (var h in All.ToArray())
        {
            if (!IsEnemy(h) || !h.IsAlive) continue;
            Vector2 p = h.transform.position;
            float t = seg.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector2.Dot(p - from, seg) / seg.sqrMagnitude) : 0f;
            if (Vector2.Distance(p, from + seg * t) > 0.9f) continue;
            Combat.Hit(h.GetComponent<Collider2D>(), new HitPayload { Damage = 4, Scaled = true }, seg.normalized, this);
        }
        var m = MiniOf(MiniSkill.Iaido);
        if (m != null && m.effect != null)
        {
            Vector2 mid = (from + to) / 2f;
            Instantiate(m.effect, mid, Quaternion.identity);
            MiniFxRpc(m == Class.quick, mid);
        }
        Sfx.Play("skill", to, 0.9f);
    }

    /// Proyectil de una habilidad corta (Disparo letal, Bola de fuego): real en el servidor y copia en los clientes.
    void FireSkillShot(MiniSkillData m, Vector2 dir, float speed, BulletSpec spec)
    {
        if (m == null || m.prefab == null || !m.prefab.TryGetComponent(out Bullet prefab)) return;
        Vector2 from = (Vector2)transform.position + dir * 0.6f;
        var b = Instantiate(prefab, from, Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
        b.Launch(dir * speed, spec, ownCollider, this, false);
        SkillShotRpc(m == Class.quick, from, dir, speed);
        Sfx.Play("skill", from, 0.8f);
    }

    /// Parpadeo: el servidor calcula el destino (se para antes de muros) y se lo manda al dueño.
    void Blink(float distance) => Dash(AimDir, distance);

    Vector2 Dash(Vector2 direction, float distance) => Dash(direction, distance, true);

    /// Salto instantáneo en una dirección, parándose antes de muros y cajas. Devuelve el destino.
    Vector2 Dash(Vector2 direction, float distance, bool puff)
    {
        Vector2 from = transform.position;
        float travel = distance;
        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(from, 0.3f, direction, distance))
        {
            if (hit.collider == ownCollider || hit.collider.isTrigger) continue;
            if (hit.collider.TryGetComponent(out HeroController _)) continue;
            travel = Mathf.Max(0f, hit.distance - 0.05f);
            break;
        }
        Vector2 to = from + direction * travel;
        if (puff)
        {
            if (blinkEffect != null)
            {
                Instantiate(blinkEffect, from, Quaternion.identity);
                Instantiate(blinkEffect, to, Quaternion.identity);
            }
            BlinkFxRpc(from, to);
        }
        MoveTo(to);
        return to;
    }

    // ---------- Habilidades cortas Q y E (docs/CLASES.md, sección 9) ----------

    /// Servidor: lanza una habilidad corta. Devuelve false si no se pudo (y no gasta la recarga).
    bool UseMini(MiniSkillData m, bool isQuick)
    {
        if (m == null || m.kind == MiniSkill.Ninguna) return false;
        Vector2 pos = transform.position;
        Vector2? fxAt = pos;
        switch (m.kind)
        {
            case MiniSkill.Carga:
            {
                // Como la Carga del guerrero de WoW: corre hasta el rival más cercano a la mira y lo aturde 1 s.
                var target = EnemyNearAim(6f);
                if (target == null) { ShowToast("Ningún rival a 6 casillas"); return false; }
                Vector2 dir = ((Vector2)target.transform.position - pos).normalized;
                float dist = Vector2.Distance(target.transform.position, pos);
                Vector2 to = Dash(dir, Mathf.Max(0f, dist - 0.7f));
                if (Vector2.Distance(to, target.transform.position) < 1.4f)
                    Combat.Hit(target.GetComponent<Collider2D>(), new HitPayload { Damage = 1, StunSeconds = 0.7f, Scaled = true }, dir, this);
                fxAt = to;
                break;
            }
            case MiniSkill.GritoDeGuerra:
                ForAlliesNear(pos, 4f, h => { h.Health.AddOvershield(2); h.GiveSpeedBuff(3f); });
                break;
            case MiniSkill.NovaEscarcha:
                ForEnemiesNear(pos, 2.5f, h =>
                {
                    Combat.Hit(h.GetComponent<Collider2D>(), new HitPayload { Damage = 1, Scaled = true }, (Vector2)h.transform.position - pos, this);
                    h.Status.Root(1.2f);
                });
                break;
            case MiniSkill.EscudoMana:
                if (!Energy.TrySpend(40)) { ShowToast("Hace falta 40 de energía"); return false; }
                Health.AddOvershield(3);
                break;
            case MiniSkill.Juicio:
            {
                Vector2 to = Dash(AimDir, 3f);
                ForEnemiesNear(to, 1.6f, h => { Combat.Hit(h.GetComponent<Collider2D>(), new HitPayload { Damage = 2, StunSeconds = 0.5f, Scaled = true }, (Vector2)h.transform.position - to, this); });
                fxAt = to;
                break;
            }
            case MiniSkill.Bendicion:
                ForAlliesNear(pos, 4f, h => { h.Health.Heal(2); h.Health.SetImmune(1f); });
                break;
            case MiniSkill.PasoSombrio:
                fxAt = Dash(AimDir, 3.5f);
                break;
            case MiniSkill.HojaEnvenenada:
                poisonCharges = 3;
                break;
            case MiniSkill.Voltereta:
                fxAt = Dash(-AimDir, 3f);
                break;
            case MiniSkill.LluviaFlechas:
            case MiniSkill.CharcoPlaga:
            {
                Vector2 at = AimPoint(m.kind == MiniSkill.LluviaFlechas ? 6f : 5f);
                if (m.prefab != null) SkillZone.SpawnServer(m.prefab.GetComponent<SkillZone>(), at, this);
                fxAt = null;
                break;
            }
            case MiniSkill.Maldicion:
            {
                var target = EnemyNearAim(7f);
                if (target == null) { ShowToast("Ningún rival a la vista"); return false; }
                Combat.Hit(target.GetComponent<Collider2D>(), new HitPayload { Damage = 1, Scaled = true }, (Vector2)target.transform.position - pos, this);
                target.Status.Slow(0.6f, 3f);
                fxAt = target.transform.position;
                break;
            }
            case MiniSkill.LuzSanadora:
            {
                var target = AllyNearAim(6f);
                target.Health.Heal(3);
                fxAt = target.transform.position;
                break;
            }
            case MiniSkill.Destello:
                ForEnemiesNear(pos, 2.5f, h => h.Status.Stun(0.8f));
                break;
            case MiniSkill.Granada:
            {
                Vector2 at = AimPoint(6f);
                grenades.Add((Time.time + 0.5f, at));
                fxAt = null;
                break;
            }
            case MiniSkill.Sobrecarga:
                rateBuffLeft = 4f;
                break;
            case MiniSkill.DisparoLetal:
                lethalTimer = LethalChargeTime;
                break;
            case MiniSkill.BolaFuego:
                FireSkillShot(m, AimDir, 11f, new BulletSpec { Hit = new HitPayload { Damage = 0, Scaled = true } });
                fxAt = null;
                break;
            case MiniSkill.Congelacion:
            {
                Vector2 at = AimPoint(6f);
                ForEnemiesNear(at, 2.5f, h => h.Status.Root(1.5f));
                fxAt = at;
                break;
            }
            case MiniSkill.Diablillos:
                if (m.prefab != null && m.prefab.TryGetComponent(out Imp imp))
                    for (int i = 0; i < 2; i++)
                    {
                        float a = i * 180f * Mathf.Deg2Rad;
                        Vector2 at = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f;
                        if (GridNav.Instance != null && !GridNav.Instance.IsWalkable(at)) at = pos;
                        Imp.SpawnServer(imp, at, this, 6f);
                    }
                break;
            case MiniSkill.Iaido:
                iaidoTimer = IaidoWindup;
                fxAt = null;
                break;
            case MiniSkill.Parada:
                parryTimer = 0.5f;
                parryCountered = false;
                break;
            case MiniSkill.Torbellino:
                Bullet.Area(pos, 2f, new HitPayload { Damage = 2, Scaled = true }, this);
                ShakeIfLocal(0.12f);
                break;
            case MiniSkill.SaltoBrutal:
            {
                Vector2 aim = AimPoint(5f);
                Vector2 dir = aim - pos;
                Vector2 to = dir.sqrMagnitude > 0.01f ? Dash(dir.normalized, dir.magnitude) : pos;
                ForEnemiesNear(to, 1.8f, h =>
                {
                    Combat.Hit(h.GetComponent<Collider2D>(), new HitPayload { Damage = 2, Scaled = true }, (Vector2)h.transform.position - to, this);
                    h.Status.Slow(0.5f, 2f);
                });
                fxAt = to;
                break;
            }
            case MiniSkill.PalmaChi:
                FireSkillShot(m, AimDir, 14f, new BulletSpec { Hit = new HitPayload { Damage = 3, Scaled = true }, Pierce = 3 });
                fxAt = null;
                break;
            case MiniSkill.PasoViento:
                fxAt = Dash(AimDir, 4f);
                Health.SetImmune(0.5f);
                break;
            case MiniSkill.InvocarEsqueleto:
                SummonSkeletons(m.prefab, 1, 6f, pos);
                break;
            case MiniSkill.ExplosionCadaver:
            {
                int n = 0;
                foreach (var minion in Imp.Alive.ToArray())
                {
                    if (minion == null || minion.Owner != this) continue;
                    Vector2 at = minion.transform.position;
                    Bullet.Area(at, 1.6f, new HitPayload { Damage = 3, Scaled = true }, this);
                    if (m.effect != null) Instantiate(m.effect, at, Quaternion.identity);
                    MiniFxRpc(isQuick, at);
                    minion.Remove();
                    n++;
                }
                if (n == 0) { ShowToast("No tienes esqueletos"); return false; }
                fxAt = null;
                break;
            }
            case MiniSkill.TotemRayos:
                if (m.prefab != null && m.prefab.TryGetComponent(out Totem boltTotem))
                    Totem.SpawnServer(boltTotem, FreeSpotNear(pos + AimDir * 0.8f), this, 6f);
                fxAt = null;
                break;
            case MiniSkill.CadenaRayos:
            {
                var first = EnemyNearAim(7f);
                if (first == null) { ShowToast("Ningún rival a la vista"); return false; }
                var chained = new List<HeroController> { first };
                var current = first;
                for (int i = 0; i < 3 && current != null; i++)
                {
                    Vector2 at = current.transform.position;
                    Combat.Hit(current.GetComponent<Collider2D>(), new HitPayload { Damage = i == 0 ? 3 : 2, Scaled = true }, at - pos, this);
                    if (m.effect != null) Instantiate(m.effect, at, Quaternion.identity);
                    MiniFxRpc(isQuick, at);
                    current = Combat.NearestEnemy(at, 3.5f, this, chained);
                    if (current != null) chained.Add(current);
                }
                fxAt = null;
                break;
            }
            case MiniSkill.Rejuvenecer:
                ForAlliesNear(pos, 3.5f, h => { h.Health.Heal(1); h.GiveRegen(3f); });
                break;
            case MiniSkill.Raices:
            {
                Vector2 at = AimPoint(6f);
                ForEnemiesNear(at, 2f, h =>
                {
                    Combat.Hit(h.GetComponent<Collider2D>(), new HitPayload { Damage = 1, Scaled = true }, (Vector2)h.transform.position - at, this);
                    h.Status.Root(1.5f);
                });
                fxAt = at;
                break;
            }
        }
        CountUse(m.kind.ToString());
        Sfx.Play("skill", pos, 0.7f);
        SkillSoundRpc();
        if (fxAt.HasValue && m.effect != null)
        {
            Instantiate(m.effect, fxAt.Value, Quaternion.identity);
            MiniFxRpc(isQuick, fxAt.Value);
        }
        return true;
    }

    /// Servidor: temporizadores de las habilidades cortas (velocidad, cadencia, granadas).
    void TickMiniEffects()
    {
        speedBuffLeft = Mathf.Max(0f, speedBuffLeft - Time.deltaTime);
        rateBuffLeft = Mathf.Max(0f, rateBuffLeft - Time.deltaTime);
        float rate = rateBuffLeft > 0f ? 1.5f : 1f;
        if (skillTimer > 0f && Class.skill == ClassSkill.Furia) rate *= 1.4f;
        if (skillTimer > 0f && Class.skill == ClassSkill.RafagaPunos) rate *= 2.2f;
        // Pasiva de la Bárbara (Rabia): con la mitad de vida o menos ataca un 30% más rápido.
        if (Class.skill == ClassSkill.Furia && Health.Current * 2 <= Health.MaxHealth) rate *= 1.3f;
        weapon.RateBoost = rate;
        // Rejuvenecer: 1 de vida por segundo mientras dure.
        if (regenLeft > 0f)
        {
            regenLeft -= Time.deltaTime;
            regenTimer -= Time.deltaTime;
            if (regenTimer <= 0f) { regenTimer = 1f; Health.Heal(1); }
        }
        // Pasiva del Druida (Savia): recupera 1 de vida cada 6 s.
        if (Class.skill == ClassSkill.FormaOso)
        {
            sapTimer += Time.deltaTime;
            if (sapTimer >= 6f) { sapTimer = 0f; Health.Heal(1); }
        }
        for (int i = grenades.Count - 1; i >= 0; i--)
        {
            if (Time.time < grenades[i].time) continue;
            Vector2 at = grenades[i].at;
            grenades.RemoveAt(i);
            Bullet.Area(at, 1.5f, new HitPayload { Damage = 3, Scaled = true }, this);
            var fx = Class.quick.kind == MiniSkill.Granada ? Class.quick.effect : Class.extra.effect;
            if (fx != null) Instantiate(fx, at, Quaternion.identity);
            ExplosionFxRpc(at);
            Sfx.Play("explosion", at);
        }
    }

    public void GiveSpeedBuff(float seconds) => speedBuffLeft = Mathf.Max(speedBuffLeft, seconds);

    /// Rejuvenecer del Druida: 1 de vida por segundo durante unos segundos.
    public void GiveRegen(float seconds)
    {
        if (regenLeft <= 0f) regenTimer = 1f;
        regenLeft = Mathf.Max(regenLeft, seconds);
    }

    /// Furia de la Bárbara: la mitad de sus golpes la curan 1. Lo llama Combat en cada golpe a un héroe.
    public void OnHitDealt()
    {
        if (skillTimer > 0f && Class != null && Class.skill == ClassSkill.Furia && UnityEngine.Random.value < 0.5f) Health.Heal(1);
    }

    /// Forma de oso: zarpazo de 4 delante cada 0,6 s.
    void BearSwipe()
    {
        bearSwipeTimer = 0.6f / Upgrades.RateScale;
        Vector2 at = (Vector2)transform.position + AimDir * 0.9f;
        ForEnemiesNear(at, 1.3f, h => Combat.Hit(h.GetComponent<Collider2D>(), new HitPayload { Damage = 4, Scaled = true }, AimDir, this));
        Health.ClearInvulnerable();
        if (Class.skillEffect != null) Instantiate(Class.skillEffect, at, Quaternion.identity);
        SkillFxRpc(at);
        swipeAnim = 0.22f;
        BearSwipeRpc();
        Sfx.Play("hit", at, 0.6f);
        CountUse("Zarpazo");
    }

    /// Esqueletos del Nigromante alrededor de un punto.
    void SummonSkeletons(GameObject prefab, int count, float seconds, Vector2 around)
    {
        if (prefab == null || !prefab.TryGetComponent(out Imp skeleton)) return;
        for (int i = 0; i < count; i++)
        {
            float a = (i * 360f / count + 90f) * Mathf.Deg2Rad;
            Imp.SpawnServer(skeleton, FreeSpotNear(around + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f), this, seconds);
        }
    }

    /// El punto si se puede pisar; si no, la posición del héroe.
    Vector2 FreeSpotNear(Vector2 at) =>
        GridNav.Instance != null && !GridNav.Instance.IsWalkable(at) ? (Vector2)transform.position : at;

    /// Hoja envenenada: gasta una carga si le quedan.
    public bool ConsumePoisonCharge()
    {
        if (poisonCharges <= 0) return false;
        poisonCharges--;
        return true;
    }

    /// Punto de la mira a como mucho 'range' casillas, parándose antes de un muro.
    Vector2 AimPoint(float range)
    {
        Vector2 from = transform.position;
        Vector2 wanted = Input != null ? Input.AimWorld : from + AimDir * range;
        Vector2 dir = wanted - from;
        float dist = Mathf.Min(range, dir.magnitude);
        if (dir.sqrMagnitude < 0.001f) dir = AimDir;
        dir.Normalize();
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(from, dir, dist))
        {
            if (hit.collider == ownCollider || hit.collider.isTrigger || hit.collider.TryGetComponent(out HeroController _)) continue;
            dist = Mathf.Max(0f, hit.distance - 0.3f);
            break;
        }
        return from + dir * dist;
    }

    void ForEnemiesNear(Vector2 at, float radius, Action<HeroController> act)
    {
        foreach (var h in All.ToArray())
            if (IsEnemy(h) && h.IsAlive && Vector2.Distance(h.transform.position, at) <= radius) act(h);
    }

    void ForAlliesNear(Vector2 at, float radius, Action<HeroController> act)
    {
        foreach (var h in All.ToArray())
            if ((h == this || h.Team == Team) && h.IsAlive && Vector2.Distance(h.transform.position, at) <= radius) act(h);
    }

    /// Rival visible más cercano a la mira dentro del alcance.
    HeroController EnemyNearAim(float range)
    {
        HeroController best = null;
        float bestScore = float.MaxValue;
        foreach (var h in All)
        {
            if (!IsEnemy(h) || !h.IsAlive || h.IsHidden) continue;
            Vector2 to = h.transform.position - transform.position;
            if (to.magnitude > range) continue;
            if (GridNav.Instance != null && !GridNav.Instance.HasLineOfSight(transform.position, h.transform.position)) continue;
            float score = to.magnitude * (2f - Vector2.Dot(to.normalized, AimDir));
            if (score < bestScore) { bestScore = score; best = h; }
        }
        return best;
    }

    /// Aliado herido más cercano a la mira dentro del alcance; si no hay, él mismo.
    HeroController AllyNearAim(float range)
    {
        HeroController best = this;
        Vector2 aimPoint = (Vector2)transform.position + AimDir * 3f;
        float bestDist = 2.5f;
        foreach (var h in All)
        {
            if (h == this || h.Team != Team || !h.IsAlive || h.Health.Current >= h.Health.MaxHealth) continue;
            if (Vector2.Distance(h.transform.position, transform.position) > range) continue;
            float d = Vector2.Distance(h.transform.position, aimPoint);
            if (d < bestDist) { bestDist = d; best = h; }
        }
        return best;
    }

    /// Equipos: anillo azul o rojo según el equipo. Todos contra todos: dorado el propio, blanco el resto.
    void UpdateTeamRing()
    {
        if (teamRing == null) return;
        var m = MatchManager.Instance;
        teamRing.enabled = !netDead.Value;
        if (m != null && m.IsTeamMode) teamRing.color = MatchManager.TeamColors[Mathf.Clamp(Team, 0, 1)];
        else teamRing.color = this == Local ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 1f, 1f, 0.45f);
        // En racha: el anillo late en naranja fuego.
        if (OnStreak) teamRing.color = Color.Lerp(teamRing.color, new Color(1f, 0.45f, 0.1f), 0.55f + 0.45f * Mathf.Sin(Time.time * 8f));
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
        bool wasOnStreak = OnStreak;
        netStreak.Value = 0;
        if (killer != null && killer != this)
        {
            killer.netKills.Value++;
            killer.netStreak.Value++;
            // Cortar una racha vale el doble: 3 puntos extra para quien la corta.
            if (wasOnStreak)
            {
                killer.netBonus.Value += MatchManager.PointsPerKill;
                StreakRpc(new NetworkObjectReference(killer.NetworkObject), false);
            }
            if (killer.netStreak.Value == StreakKills) killer.StreakRpc(default, true);
            killer.OnKillServer(this);
        }
        // Pasiva de la Bruja (Contagio): si muere envenenado por una bruja, el veneno salta a los cercanos.
        var poisoner = Status.Poisoner;
        if (Status.Poisoned && poisoner != null && poisoner.Class != null && poisoner.Class.skill == ClassSkill.DrenarVida)
        {
            foreach (var h in All)
                if (h != this && poisoner.IsEnemy(h) && h.IsAlive && Vector2.Distance(h.transform.position, transform.position) < 2.5f)
                    h.Status.Poison(2, 2f, poisoner);
        }
        Status.Clear();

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
        lethalTimer = iaidoTimer = parryTimer = dodgeTimer = 0f;
        stormTicks = 0;
        SyncStateToNet();
        KillHappened?.Invoke(killer, this);
        KillFeedRpc(killer != null ? new NetworkObjectReference(killer.NetworkObject) : default, killer != null);
    }

    /// Servidor: efectos al hacer una baja (robo de vida, Colmillos de Medianoche, Fe dla Sacerdotisa).
    void OnKillServer(HeroController victim)
    {
        // Pasiva del Nigromante (Cosecha): cada baja levanta un esqueleto durante 5 s donde cayó el rival.
        if (Class != null && Class.skill == ClassSkill.AlzarMuertos) SummonSkeletons(Class.skillPrefab, 1, 5f, victim.transform.position);
        int heal = Upgrades.HealOnKill;
        if (heal > 0) Health.Heal(heal);
        if (ActiveWeapon != null && ActiveWeapon.special == WeaponSpecial.BajaRecargaHabilidad) ResetSkillCooldown();
        // Pasiva del Samurái (Bushido): cada baja le devuelve el Iaido.
        if (Class != null && Class.skill == ClassSkill.TormentaAcero) quickCooldown = 0f;
        foreach (var h in All)
            if (h.Team == Team && h.IsAlive && h.Class != null && h.Class.skill == ClassSkill.Egida) h.Health.Heal(1);
    }

    void Respawn()
    {
        Vector2 point = SpawnPoint.PickFor(this);
        Health.ResetFull();
        Energy.Refill();
        Status.Clear();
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
        // Esquiva vista en todos los ordenadores: voltereta (giro completo) o salto (arco de 4 píxeles).
        if (Dodging && !wasDodging) { dodgeAnim = 0.3f; dodgeRolled = Class.rollDodge; }
        wasDodging = Dodging;
        dodgeAnim = Mathf.Max(0f, dodgeAnim - Time.deltaTime);
        if (Class.HasFrames) AnimateFrames();
        else AnimateBob();
        float k = 1f - dodgeAnim / 0.3f;
        bool hasDodgeFrames = Class.dodgeFrames != null && Class.dodgeFrames.Length > 0 && Class.HasFrames && !IsBear;
        if (dodgeAnim > 0f && hasDodgeFrames) body.localRotation = Quaternion.identity;
        else if (dodgeAnim > 0f && dodgeRolled)
            body.localRotation = Quaternion.Euler(0f, 0f, (bodyRenderer.flipX ? 360f : -360f) * k);
        else
        {
            body.localRotation = Quaternion.identity;
            if (dodgeAnim > 0f) body.localPosition += new Vector3(0f, Mathf.Sin(k * Mathf.PI) * 0.25f, 0f);
        }
    }

    void AnimateBob()
    {
        float speed01 = Mathf.Clamp01(Velocity.magnitude / Class.moveSpeed);
        bobTime = speed01 > 0.1f ? bobTime + Time.deltaTime * 14f : 0f;
        float hop = Mathf.Abs(Mathf.Sin(bobTime));
        body.localPosition = new Vector3(0f, hop * 0.125f * speed01, 0f);
        float squash = 1f - (1f - hop) * 0.08f * speed01;
        body.localScale = new Vector3(2f - squash, squash, 1f);

        float alpha = Health.Invulnerable && dodgeAnim <= 0f && Mathf.Repeat(Time.time * 12f, 1f) < 0.5f ? 0.35f : 1f;
        bodyRenderer.color = new Color(1f, 1f, 1f, StealthAlpha(alpha));
    }

    /// Sombra: invisible para los rivales, medio transparente para él y sus aliados.
    float StealthAlpha(float alpha)
    {
        bool hidden = HiddenFromLocal;
        weapon.SetHidden(hidden || IsBear);
        if (teamRing != null && hidden) teamRing.enabled = false;
        if (hidden) return 0f;
        return IsHidden ? Mathf.Min(alpha, 0.4f) : alpha;
    }

    /// Fotogramas: muerte (una vez), daño (0,25 s), andar a 10 por segundo, reposo a 5 por segundo.
    /// Los pies se apoyan a la altura de la colisión.
    void AnimateFrames()
    {
        animTime += Time.deltaTime;
        hurtTimer -= Time.deltaTime;
        float speed = Velocity.magnitude;
        bool bear = IsBear && Class.bearIdleFrames != null && Class.bearIdleFrames.Length > 0;
        var idleFrames = bear ? Class.bearIdleFrames : Class.idleFrames;
        var walkFrames = bear && Class.bearWalkFrames != null && Class.bearWalkFrames.Length > 0 ? Class.bearWalkFrames : Class.walkFrames;
        bool walking = speed > 0.6f && deathTimer < 0f && walkFrames != null && walkFrames.Length > 0;
        if (walking != wasWalking && deathTimer < 0f) squash = 1f;
        wasWalking = walking;
        if (walking)
        {
            // 12 fotogramas por segundo a velocidad normal; más lento si va despacio (ralentizado, tanque).
            // Si retrocede (se mueve contra donde apunta) el ciclo va hacia atrás y los pies no patinan.
            float rate = 12f * Mathf.Clamp(speed / Mathf.Max(0.1f, Class.moveSpeed), 0.5f, 1.5f);
            float dir = Vector2.Dot(Velocity, AimDir) < -0.2f * speed ? -1f : 1f;
            walkPhase = Mathf.Repeat(walkPhase + dir * rate * Time.deltaTime, walkFrames.Length * 10f);
            // Polvo en cada pisada (fotogramas 0 y 3 del ciclo de 6), salvo si está oculto para este jugador.
            int step = Mathf.FloorToInt(walkPhase / 3f);
            if (step != lastStep)
            {
                lastStep = step;
                if (!HiddenFromLocal) StepDust.Spawn(transform.position + new Vector3(0f, -0.5f, 0f), (step & 1) == 0 ? -1f : 1f);
            }
        }
        else lastStep = -1;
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
        else if (dodgeAnim > 0f && !bear && Class.dodgeFrames != null && Class.dodgeFrames.Length > 0)
        {
            int n = Class.dodgeFrames.Length;
            frame = Class.dodgeFrames[Mathf.Clamp(Mathf.FloorToInt((1f - dodgeAnim / 0.3f) * n), 0, n - 1)];
        }
        else if (!bear && hurtTimer > 0f && Class.hurtFrames != null && Class.hurtFrames.Length > 0)
        {
            frame = Class.hurtFrames[Mathf.Min(Class.hurtFrames.Length - 1, Mathf.FloorToInt((0.25f - hurtTimer) * 8f))];
        }
        else if (walking)
        {
            frame = walkFrames[Mathf.FloorToInt(walkPhase) % walkFrames.Length];
        }
        else
        {
            frame = idleFrames[Mathf.FloorToInt(animTime * 5f) % idleFrames.Length];
        }
        bodyRenderer.sprite = frame;
        // Lienzo con los pies a 1 píxel del borde inferior: se sube para que pisen en y = -0,5.
        // Al andar el cuerpo sube 1 píxel entre pisada y pisada.
        float px = 1f / frame.pixelsPerUnit;
        float halfHeight = frame.rect.height / frame.pixelsPerUnit / 2f;
        float hop = walking && deathTimer < 0f && Mathf.Repeat(walkPhase, 3f) >= 1f && Mathf.Repeat(walkPhase, 3f) < 2.5f ? px : 0f;
        body.localPosition = new Vector3(0f, halfHeight - px - 0.5f + hop, 0f);
        // Aplastado breve al arrancar y al frenar (ancho +6 %, alto -6 %), con los pies quietos.
        squash = Mathf.MoveTowards(squash, 0f, Time.deltaTime * 6f);
        float sq = squash * 0.06f;
        body.localScale = new Vector3(1f + sq, 1f - sq, 1f);
        body.localPosition -= new Vector3(0f, halfHeight * sq, 0f);
        swipeAnim = Mathf.Max(0f, swipeAnim - Time.deltaTime);
        if (bear && swipeAnim > 0f)
        {
            float lunge = Mathf.Sin((1f - swipeAnim / 0.22f) * Mathf.PI);
            body.localPosition += (Vector3)(AimDir * (0.3f * lunge));
            body.localScale *= 1f + 0.15f * lunge;
        }

        float alpha = Health.Invulnerable && deathTimer < 0f && dodgeAnim <= 0f && Mathf.Repeat(Time.time * 12f, 1f) < 0.5f ? 0.35f : 1f;
        bodyRenderer.color = new Color(1f, 1f, 1f, StealthAlpha(alpha));
    }

    // ---------- RPC ----------

    [Rpc(SendTo.Server)] void SkillRpc() => proxy.QueueSkill();
    [Rpc(SendTo.Server)] void QuickRpc() => proxy.QueueQuick();
    [Rpc(SendTo.Server)] void ExtraRpc() => proxy.QueueExtra();
    [Rpc(SendTo.Server)] void DodgeRpc() => proxy.QueueDodge();

    [Rpc(SendTo.NotServer)]
    void SkillShotRpc(bool isQuick, Vector2 from, Vector2 dir, float speed)
    {
        var m = Class == null ? null : isQuick ? Class.quick : Class.extra;
        if (m == null || m.prefab == null || !m.prefab.TryGetComponent(out Bullet prefab)) return;
        var b = Instantiate(prefab, from, Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
        b.Launch(dir * speed, default, ownCollider, this, true);
        Sfx.Play("skill", from, 0.8f);
    }

    [Rpc(SendTo.NotServer)]
    void MiniFxRpc(bool isQuick, Vector2 at)
    {
        var m = Class == null ? null : isQuick ? Class.quick : Class.extra;
        if (m != null && m.effect != null) Instantiate(m.effect, at, Quaternion.identity);
    }

    [Rpc(SendTo.NotServer)]
    void ExplosionFxRpc(Vector2 at)
    {
        if (Class == null) return;
        var fx = Class.quick.kind == MiniSkill.Granada ? Class.quick.effect : Class.extra.effect;
        if (fx != null) Instantiate(fx, at, Quaternion.identity);
        Sfx.Play("explosion", at);
    }
    [Rpc(SendTo.Server)] void ForgeRpc() => proxy.QueueForge();
    [Rpc(SendTo.Server)] void ClassRpc(int index) => proxy.QueueClass(index);
    [Rpc(SendTo.Server)] void ChoiceRpc(int index) => proxy.QueueChoice(index);

    [Rpc(SendTo.NotServer)]
    void SkillSoundRpc() => Sfx.Play("skill", transform.position, 0.8f);

    [Rpc(SendTo.NotServer)]
    void BearSwipeRpc() => swipeAnim = 0.22f;

    /// Efecto de la habilidad principal aquí y en los clientes.
    void PlaySkillFx(Vector2 at)
    {
        if (Class.skillEffect == null) return;
        Instantiate(Class.skillEffect, at, Quaternion.identity);
        SkillFxRpc(at);
    }

    [Rpc(SendTo.NotServer)]
    void SkillFxRpc(Vector2 at)
    {
        if (Class != null && Class.skillEffect != null) Instantiate(Class.skillEffect, at, Quaternion.identity);
    }

    [Rpc(SendTo.NotServer)]
    void AttackFxRpc(float usedAngle, bool special) => weapon.PlayRemote(ownCollider, this, usedAngle, special, 0);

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

    [Rpc(SendTo.Everyone)]
    void StreakRpc(NetworkObjectReference byRef, bool started)
    {
        HeroController by = null;
        if (!started && byRef.TryGet(out NetworkObject obj)) by = obj.GetComponent<HeroController>();
        StreakChanged?.Invoke(this, started, by);
        if (started) Sfx.Play("levelup", transform.position, 0.7f);
    }

    [Rpc(SendTo.NotServer)]
    void KillFeedRpc(NetworkObjectReference killerRef, bool hasKiller)
    {
        HeroController killer = null;
        if (hasKiller && killerRef.TryGet(out NetworkObject obj)) killer = obj.GetComponent<HeroController>();
        KillHappened?.Invoke(killer, this);
    }
}
