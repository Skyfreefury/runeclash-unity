using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;

/// Genera el prototipo jugable (F2): arte provisional, datos de clases y armas, prefabs y la sala de pruebas.
/// Menú Runeclash > Generar prototipo, o -executeMethod PrototypeSetup.Run. Se puede repetir.
/// El arte es de programador y se sustituirá por el encargado a Gemini o ChatGPT (docs/ARTE.md).
public static partial class PrototypeSetup
{
    const string ArtDir = "Assets/_Game/Art/Proto";
    const string TileDir = "Assets/_Game/Data/Tiles";
    const string WeaponDir = "Assets/_Game/Data/Weapons";
    const string ClassDir = "Assets/_Game/Data/Classes";
    const string PrefabDir = "Assets/_Game/Prefabs";
    const string MainScene = "Assets/_Game/Scenes/Main.unity";

    const int RoomWidth = 44;
    const int RoomHeight = 30;
    const int HeroOrder = 10;

    static readonly Dictionary<char, Color32> Palette = new()
    {
        ['O'] = new Color32(26, 20, 34, 255),    // contorno
        ['H'] = new Color32(196, 204, 220, 255), // acero claro
        ['h'] = new Color32(132, 140, 168, 255), // acero en sombra
        ['V'] = new Color32(40, 36, 56, 255),    // visera, ojos
        ['E'] = new Color32(255, 214, 92, 255),  // ojos que brillan
        ['B'] = new Color32(214, 72, 64, 255),   // tabardo rojo
        ['b'] = new Color32(150, 44, 52, 255),   // tabardo en sombra
        ['F'] = new Color32(98, 66, 52, 255),    // botas
        ['G'] = new Color32(178, 188, 210, 255), // hoja
        ['g'] = new Color32(96, 102, 132, 255),  // metal oscuro
        ['Y'] = new Color32(232, 184, 72, 255),  // oro
        ['W'] = new Color32(255, 250, 230, 255), // blanco cálido
        ['R'] = new Color32(222, 70, 70, 255),   // rojo
        ['T'] = new Color32(150, 104, 64, 255),  // madera
        ['P'] = new Color32(122, 74, 186, 255),  // túnica morada
        ['p'] = new Color32(84, 48, 140, 255),   // túnica en sombra
        ['M'] = new Color32(196, 136, 255, 255), // magia arcana
        ['K'] = new Color32(232, 184, 150, 255), // piel
        ['C'] = new Color32(130, 214, 255, 255), // escarcha
        ['c'] = new Color32(64, 140, 222, 255),  // escarcha en sombra
        ['U'] = new Color32(110, 245, 215, 255), // runa
        ['u'] = new Color32(40, 160, 150, 255),  // runa en sombra
        ['N'] = new Color32(255, 150, 60, 255),  // fuego
        ['n'] = new Color32(200, 70, 40, 255),   // fuego en sombra
    };

    static readonly string[] KnightRows =
    {
        "................",
        "....OOOOOOOO....",
        "...OHHHHHHHhO...",
        "..OHHHHHHHHhhO..",
        "..OHVVVVVVVVhO..",
        "..OHVEVVVVEVhO..",
        "..OHVVVVVVVVhO..",
        "...OHHHHHHHhO...",
        "..OOBBBYBBBbOO..",
        ".OHOBBBYBBBbOhO.",
        ".OHOBBBYBBBbOhO.",
        "..OOBBBYBBbbOO..",
        "...OBBBBBBbbO...",
        "...OFFO..OFFO...",
        "...OFFO..OFFO...",
        "....OO....OO....",
    };

    static readonly string[] MageRows =
    {
        ".......OO.......",
        "......OPPO......",
        ".....OPPPpO.....",
        "....OPPPPPpO....",
        "..OOYYYYYYYYOO..",
        "...OKKVKKVKKO...",
        "...OKKKKKKKKO...",
        "...OWWWWWWWWO...",
        "..OPPWWWWWWPpO..",
        ".OPPPPWWWWPPppO.",
        ".OKOPPPYPPPpOKO.",
        "..OOPPPYPPPpOO..",
        "...OPPPYPPPpO...",
        "...OPPPYPPppO...",
        "...OPPPPPPppO...",
        "....OOOOOOOO....",
    };

    static readonly string[] SwordRows =
    {
        "..O...........",
        "OOYOOOOOOOOOO.",
        "OTYGGGGGGGGGGO",
        "OOYOOOOOOOOOO.",
        "..O...........",
    };

    static readonly string[] GreatswordRows =
    {
        "...O..............",
        "...OO.............",
        "OOOYOOOOOOOOOOOOO.",
        "OTTYGGGGGGGGGGGGGO",
        "OTTYgggggggggggggO",
        "OOOYOOOOOOOOOOOOO.",
        "...OO.............",
    };

    static readonly string[] ArcaneStaffRows =
    {
        "............OOO.",
        "OOOOOOOOOOOOMWMO",
        "OTTTTTTTTTTOMMPO",
        "OOOOOOOOOOOOOPO.",
        ".............O..",
    };

    static readonly string[] FrostStaffRows =
    {
        "............OOO.",
        "OOOOOOOOOOOOCWCO",
        "OTTTTTTTTTTOCCcO",
        "OOOOOOOOOOOOOcO.",
        ".............O..",
    };

    static readonly string[] AxeRows =
    {
        "..........OO..",
        ".........OGGO.",
        "OOOOOOOOOOGGGO",
        "OTTTTTTTTTOGGO",
        "OOOOOOOOOOGGGO",
        ".........OGGO.",
        "..........OO..",
    };

    static readonly string[] LightningWandRows =
    {
        "........OYO",
        "OOOOOOOOYWY",
        "OTTTTTTTOYO",
        "OOOOOOOO...",
    };

    static readonly string[] BoltRows =
    {
        "..WY....",
        "YWWWWWWY",
        "....YW..",
    };

    static readonly string[] RuneRows =
    {
        "...O...",
        "..OUO..",
        ".OUWUO.",
        "OUWUuuO",
        ".OUuuO.",
        "..OuO..",
        "...O...",
    };

    static readonly string[] MeteorRows =
    {
        "...NNN...",
        ".NNYYYNN.",
        ".NYWWWYN.",
        "NYWWWWWYN",
        "NYWWWWWYN",
        "NYWWWWWYN",
        ".NYWWWYn.",
        ".nNYYYNn.",
        "...nnn...",
    };

    static readonly string[] ArcaneOrbRows =
    {
        "..MMM..",
        ".MWWWM.",
        "MWWWWWM",
        "MWWWWWM",
        "MWWWWWM",
        ".MWWWM.",
        "..MMM..",
    };

    static readonly string[] FrostOrbRows =
    {
        "..C..",
        ".CWC.",
        "CWWWC",
        ".CWC.",
        "..C..",
    };

    static readonly string[] TurretBulletRows =
    {
        ".RR.",
        "RWWR",
        "RWWR",
        ".RR.",
    };

    static readonly string[] ShieldRows =
    {
        ".OOOOO.",
        "OGHHHgO",
        "OGHYHgO",
        "OGHYHgO",
        "OGYYYgO",
        "OGHYHgO",
        "OGHYHgO",
        "OGHHHgO",
        "OGHHHgO",
        ".OGHgO.",
        "..OGO..",
        "...O...",
    };

    static readonly string[] FlashRows =
    {
        "...Y...",
        ".Y.W.Y.",
        "..WWW..",
        "YWWWWWY",
        "..WWW..",
        ".Y.W.Y.",
        "...Y...",
    };

    static readonly string[] SparkRows =
    {
        "W...W",
        ".WYW.",
        ".YWY.",
        ".WYW.",
        "W...W",
    };

    static readonly string[] CrosshairRows =
    {
        "....W....",
        "....W....",
        ".........",
        ".........",
        "WW..R..WW",
        ".........",
        ".........",
        "....W....",
        "....W....",
    };

    static readonly string[] DummyRows =
    {
        "................",
        ".....OOOOOO.....",
        "....ORRRRRRO....",
        "...ORRWWWWRRO...",
        "...ORWRRRRWRO...",
        "...ORWRWWRWRO...",
        "...ORWRWWRWRO...",
        "...ORWRRRRWRO...",
        "...ORRWWWWRRO...",
        "....ORRRRRRO....",
        ".....OOTTOO.....",
        "......OTTO......",
        "......OTTO......",
        ".....OTTTTO.....",
        "....OTTTTTTO....",
        "....OOOOOOOO....",
    };

    static readonly string[] TurretRows =
    {
        "....OOOOOO....",
        "..OOggggggOO..",
        ".OggGGGGGGggO.",
        ".OgGGRRRRGGgO.",
        "OggGRWWWWRGggO",
        "OgGGRWOOWRGGgO",
        "OgGGRWOOWRGGgO",
        "OggGRWWWWRGggO",
        ".OgGGRRRRGGgO.",
        ".OggGGGGGGggO.",
        "..OOggggggOO..",
        "....OOOOOO....",
        "...OTTTTTTO...",
        "..OOOOOOOOOO..",
    };

    [MenuItem("Runeclash/Generar prototipo")]
    public static void Run()
    {
        foreach (var dir in new[] { ArtDir, TileDir, WeaponDir, ClassDir, PrefabDir }) EnsureFolder(dir);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // Arte
        var knight = SpriteFromRows("knight", KnightRows);
        var mage = SpriteFromRows("mage", MageRows);
        var sword = SpriteFromRows("sword", SwordRows);
        var greatsword = SpriteFromRows("greatsword", GreatswordRows);
        var arcaneStaff = SpriteFromRows("arcane_staff", ArcaneStaffRows);
        var frostStaff = SpriteFromRows("frost_staff", FrostStaffRows);
        var arcaneOrb = Art("Fx/arcane_orb", SpriteFromRows("arcane_orb", ArcaneOrbRows));
        var frostOrb = SpriteFromRows("frost_orb", FrostOrbRows);
        var turretBullet = SpriteFromRows("turret_bullet", TurretBulletRows);
        var shield = Art("Fx/shield", SpriteFromRows("shield", ShieldRows));
        var flash = SpriteFromRows("muzzle_flash", FlashRows);
        var spark = Art("Fx/hit_spark", SpriteFromRows("hit_spark", SparkRows));
        var crosshair = Art("Fx/crosshair", SpriteFromRows("crosshair", CrosshairRows));
        var dummy = SpriteFromRows("dummy", DummyRows);
        var turret = SpriteFromRows("turret", TurretRows);
        var slash = SpriteFromTexture("slash", SlashTexture());
        var puff = SpriteFromTexture("blink_puff", RingTexture(14, 4.5f, 6.5f, Palette['M']));
        var floorA = SpriteFromTexture("floor_a", FloorTexture(11));
        var floorB = SpriteFromTexture("floor_b", FloorTexture(29));
        var wall = SpriteFromTexture("wall", WallTexture());

        MakeTile("floor_a", Art("Tiles/floor_a", floorA), Tile.ColliderType.None);
        MakeTile("floor_b", Art("Tiles/floor_b", floorB), Tile.ColliderType.None);
        MakeTile("wall", Art("Tiles/wall", wall), Tile.ColliderType.Grid);
        MakeTile("floor_blue", Art("Tiles/floor_blue", SpriteFromTexture("floor_blue", FloorTexture(41, new Color32(52, 62, 96, 255)))), Tile.ColliderType.None);
        MakeTile("floor_red", Art("Tiles/floor_red", SpriteFromTexture("floor_red", FloorTexture(53, new Color32(92, 52, 62, 255)))), Tile.ColliderType.None);
        MakeTile("gate", SpriteFromTexture("gate", GateTexture()), Tile.ColliderType.Grid);
        SpriteFromTexture("team_ring", RingEllipse());

        // Efectos y proyectiles
        var sparkPrefab = MakeEffect("HitSpark", spark, 0.2f, new Color(1f, 0.8f, 0.4f), 0.9f, 1f);
        var slashPrefab = MakeEffect("Slash", slash, 0.1f, Color.white, 0f, 0f);
        var puffPrefab = MakeEffect("BlinkPuff", puff, 0.25f, new Color(0.75f, 0.5f, 1f), 1f, 1.6f);
        var arcaneBullet = MakeBullet("OrbeArcano", arcaneOrb, sparkPrefab, new Color(0.75f, 0.5f, 1f));
        var frostBullet = MakeBullet("OrbeEscarcha", frostOrb, sparkPrefab, new Color(0.5f, 0.8f, 1f));
        var turretShot = MakeBullet("BalaTorreta", turretBullet, sparkPrefab, new Color(1f, 0.35f, 0.3f));

        var axe = SpriteFromRows("war_axe", AxeRows);
        var lightningWand = SpriteFromRows("lightning_wand", LightningWandRows);
        var bolt = SpriteFromRows("bolt", BoltRows);
        var boltBullet = MakeBullet("Rayo", bolt, sparkPrefab, new Color(1f, 0.95f, 0.5f));

        // Datos: armas exclusivas de cada clase (docs/CLASES.md, sección 5)
        var longsword = MakeWeapon("espada_larga", w =>
        {
            w.displayName = "Espada larga"; w.sprite = Art("Weapons/espada_larga", sword); w.holdDistance = 0.45f;
            w.melee = true; w.damage = 3; w.attacksPerSecond = 2.6f; w.meleeRange = 1.4f; w.meleeArcDegrees = 120f;
            w.slashEffect = slashPrefab; w.shake = 0.05f;
        });
        var heavy = MakeWeapon("mandoble", w =>
        {
            w.displayName = "Mandoble"; w.sprite = Art("Weapons/mandoble", greatsword); w.holdDistance = 0.55f;
            w.melee = true; w.damage = 5; w.attacksPerSecond = 1.5f; w.meleeRange = 1.7f; w.meleeArcDegrees = 150f;
            w.slashEffect = slashPrefab; w.shake = 0.1f;
        });
        var warAxe = MakeWeapon("hacha_guerra", w =>
        {
            w.displayName = "Hacha de guerra"; w.sprite = Art("Weapons/hacha_guerra", axe); w.holdDistance = 0.5f;
            w.melee = true; w.damage = 3; w.attacksPerSecond = 2.2f; w.meleeRange = 1.4f; w.meleeArcDegrees = 180f;
            w.slashEffect = slashPrefab; w.shake = 0.08f;
        });
        var arcane = MakeWeapon("baston_arcano", w =>
        {
            w.displayName = "Bastón arcano"; w.sprite = Art("Weapons/baston_arcano", arcaneStaff); w.holdDistance = 0.4f;
            w.damage = 2; w.attacksPerSecond = 3.5f; w.energyCost = 3; w.projectile = arcaneBullet;
            w.projectileSpeed = 11f; w.spreadDegrees = 2f; w.recoil = 0.06f; w.shake = 0.04f;
        });
        var frost = MakeWeapon("baston_escarcha", w =>
        {
            w.displayName = "Bastón de escarcha"; w.sprite = Art("Weapons/baston_escarcha", frostStaff); w.holdDistance = 0.4f;
            w.damage = 1; w.attacksPerSecond = 3f; w.energyCost = 4; w.projectile = frostBullet;
            w.projectileSpeed = 13f; w.projectileCount = 3; w.spreadDegrees = 12f; w.recoil = 0.08f; w.shake = 0.05f;
        });
        var lightning = MakeWeapon("varita_rayo", w =>
        {
            // El salto a 2 rivales llega en F7; de momento es un rayo rápido de 3 de daño.
            w.displayName = "Varita de rayo"; w.sprite = Art("Weapons/varita_rayo", lightningWand); w.holdDistance = 0.35f;
            w.damage = 3; w.attacksPerSecond = 2.5f; w.energyCost = 5; w.projectile = boltBullet;
            w.projectileSpeed = 18f; w.spreadDegrees = 1f; w.recoil = 0.05f; w.shake = 0.06f;
        });

        // Runas, legendarias y sus efectos (F4)
        var runeSprite = Art("Fx/rune", SpriteFromRows("rune", RuneRows));
        var meteorSprite = SpriteFromRows("meteor", MeteorRows);
        var blast = SpriteFromTexture("explosion", RingTexture(40, 12f, 19f, Palette['N']));
        var waveSprite = SpriteFromTexture("light_wave", SlashTexture());
        var blastPrefab = MakeEffect("Explosion", blast, 0.25f, new Color(1f, 0.6f, 0.25f), 1.4f, 3f);
        AnimateEffect(blastPrefab, "explosion", 0.5f, 1.4f);
        var meteorBullet = MakeBullet("Meteoro", meteorSprite, sparkPrefab, new Color(1f, 0.55f, 0.2f));
        SetFloat(meteorBullet, "explosionRadius", 1.6f);
        SetInt(meteorBullet, "explosionDamage", 4);
        Set(meteorBullet, "explosionEffect", blastPrefab);
        var waveBullet = MakeBullet("OndaDeLuz", waveSprite, sparkPrefab, new Color(1f, 0.9f, 0.5f));
        SetBool(waveBullet, "pierce", true);
        SetFloat(waveBullet, "lifetime", 0.5f);
        waveBullet.GetComponent<SpriteRenderer>().color = new Color(1f, 0.85f, 0.4f);
        EditorUtility.SetDirty(waveBullet.gameObject);
        MakeRunePrefab(runeSprite);

        var dawnOath = MakeWeapon("juramento_alba", w =>
        {
            w.displayName = "Juramento del Alba"; w.sprite = Art("Weapons/juramento_alba", greatsword); w.holdDistance = 0.55f;
            w.melee = true; w.damage = 3; w.attacksPerSecond = 2.4f; w.meleeRange = 1.5f; w.meleeArcDegrees = 140f;
            w.slashEffect = slashPrefab; w.shake = 0.1f;
            w.special = WeaponSpecial.OndaDeLuz; w.specialProjectile = waveBullet; w.specialDamage = 2; w.specialSpeed = 12f;
        });
        var meteorStaff = MakeWeapon("baston_meteoros", w =>
        {
            w.displayName = "Bastón de meteoros"; w.sprite = Art("Weapons/baston_meteoros", arcaneStaff); w.holdDistance = 0.4f;
            w.damage = 2; w.attacksPerSecond = 3.5f; w.energyCost = 3; w.projectile = arcaneBullet;
            w.projectileSpeed = 11f; w.spreadDegrees = 2f; w.recoil = 0.06f; w.shake = 0.05f;
            w.special = WeaponSpecial.CadaNDisparos; w.specialProjectile = meteorBullet; w.specialDamage = 2;
            w.specialSpeed = 9f; w.specialEvery = 5;
        });

        // Datos: clases (docs/CLASES.md, sección 4). Requisitos de desbloqueo de la sección 2.
        var knightClass = MakeClass("caballero", c =>
        {
            c.displayName = "Caballero"; c.role = "Tanque"; ApplyClassArt(c, "knight", knight);
            c.maxHealth = 9; c.maxShield = 6; c.maxEnergy = 120; c.moveSpeed = 5.4f;
            c.rollDodge = true;
            c.weapons = Unlocks(longsword, heavy, warAxe, dawnOath);
            c.skill = ClassSkill.MurallaDeEscudo; c.skillName = "Muralla de escudo";
            c.skillCooldown = 12f; c.skillDuration = 3f; c.skillValue = 0.15f;
        });
        var mageClass = MakeClass("mago", c =>
        {
            c.displayName = "Mago"; c.role = "Control y área"; ApplyClassArt(c, "mage", mage);
            c.maxHealth = 5; c.maxShield = 4; c.maxEnergy = 240; c.energyRegenPerSecond = 3f; c.moveSpeed = 5.5f;
            c.weapons = Unlocks(arcane, frost, lightning, meteorStaff);
            c.skill = ClassSkill.Parpadeo; c.skillName = "Parpadeo";
            c.skillCooldown = 8f; c.skillValue = 4f;
        });
        AssetDatabase.SaveAssets();

        // F7: las otras 6 clases, sus armas y los objetos de red nuevos (PrototypeSetupF7.cs).
        var extra = MakeF7Content(knight, mage, sparkPrefab, slashPrefab, blastPrefab, waveBullet, turretShot, turret, bolt, arcaneOrb, arcaneStaff);
        AssetDatabase.SaveAssets();

        // Prefabs (orden de las teclas 1 a 8)
        var classes = new List<ClassData> { knightClass, mageClass };
        classes.AddRange(extra);
        MakeHeroPrefab("Hero", classes.ToArray(), shield, flash, puffPrefab, false);
        MakeHeroPrefab("Bot", classes.ToArray(), shield, flash, puffPrefab, true);
        MakeDummyPrefab(dummy);
        MakeTurretPrefab(turret, turretShot);
        AssetDatabase.SaveAssets();
        MakeMatchPrefab();
        MakePrefabList();
        AssetDatabase.SaveAssets();

        BuildScene(crosshair);
        AssetDatabase.SaveAssets();
        Debug.Log("[PrototypeSetup] Prototipo generado.");
    }

    /// Inicial, nivel 2 (2 bajas o minuto 2), nivel 3 (5 bajas o minuto 5) y legendaria de la forja (15 runas).
    static WeaponUnlock[] Unlocks(WeaponData starting, WeaponData level2, WeaponData level3, WeaponData legendary) => new[]
    {
        new WeaponUnlock { weapon = starting },
        new WeaponUnlock { weapon = level2, kills = 2, seconds = 120f },
        new WeaponUnlock { weapon = level3, kills = 5, seconds = 300f },
        new WeaponUnlock { weapon = legendary, runeCost = 15 },
    };

    /// Solo sincroniza la posición X e Y; giro y escala son visuales locales.
    static void ConfigureTransform(NetworkTransform nt, NetworkTransform.AuthorityModes mode)
    {
        nt.AuthorityMode = mode;
        nt.SyncPositionZ = false;
        nt.SyncRotAngleX = false;
        nt.SyncRotAngleY = false;
        nt.SyncRotAngleZ = false;
        nt.SyncScaleX = false;
        nt.SyncScaleY = false;
        nt.SyncScaleZ = false;
        nt.Interpolate = true;
    }

    /// Objeto de red con la sala y el reloj de la partida; lo crea el servidor al abrir la sala.
    static void MakeMatchPrefab()
    {
        var root = new GameObject("Match");
        root.AddComponent<NetworkObject>();
        var match = root.AddComponent<MatchManager>();
        Set(match, "heroPrefab", AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Hero.prefab"));
        Set(match, "botPrefab", AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Bot.prefab"));
        SavePrefab(root, "Match");
    }

    /// Lista de prefabs que el NetworkManager puede crear en red.
    static NetworkPrefabsList MakePrefabList()
    {
        const string path = "Assets/_Game/Data/NetworkPrefabs.asset";
        AssetDatabase.DeleteAsset(path);
        var list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
        foreach (var name in new[] { "Hero", "Bot", "Rune", "Match" }.Concat(F7NetworkPrefabs))
            list.Add(new NetworkPrefab { Prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab") });
        AssetDatabase.CreateAsset(list, path);
        return list;
    }

    static void MakeRunePrefab(Sprite sprite)
    {
        var root = new GameObject("Rune");
        var col = root.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.4f;
        var visual = new GameObject("Sprite");
        visual.transform.SetParent(root.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder - 3;
        Set(root.AddComponent<Rune>(), "sprite", sr);
        AddLight(root, new Color(0.45f, 1f, 0.85f), 0.6f, 1.1f);
        root.AddComponent<NetworkObject>();
        ConfigureTransform(root.AddComponent<NetworkTransform>(), NetworkTransform.AuthorityModes.Server);
        SavePrefab(root, "Rune");
    }

    // ---------- Arte ----------

    static Sprite SpriteFromRows(string name, string[] rows)
    {
        int h = rows.Length;
        int w = 0;
        foreach (var r in rows) w = Mathf.Max(w, r.Length);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            char c = x < rows[y].Length ? rows[y][x] : '.';
            // Las filas se escriben de arriba abajo; la textura empieza abajo.
            tex.SetPixel(x, h - 1 - y, Palette.TryGetValue(c, out var col) ? col : new Color32(0, 0, 0, 0));
        }
        return SpriteFromTexture(name, tex);
    }

    static Sprite SpriteFromTexture(string name, Texture2D tex)
    {
        string path = $"{ArtDir}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Texture2D Blank(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var clear = new Color32(0, 0, 0, 0);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            tex.SetPixel(x, y, clear);
        return tex;
    }

    /// Media luna blanca para el tajo. Su centro de giro queda a la izquierda del sprite, donde está el héroe.
    static Texture2D SlashTexture()
    {
        const int w = 16, h = 28;
        var tex = Blank(w, h);
        Vector2 center = new(-4f, h / 2f);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - center;
            float r = d.magnitude;
            float a = Mathf.Abs(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            if (r < 13f || r > 17f || a > 55f) continue;
            float edge = 1f - a / 55f;
            byte alpha = (byte)(255 * Mathf.Clamp01(edge * 1.6f));
            tex.SetPixel(x, y, r > 15.5f ? new Color32(255, 236, 170, alpha) : new Color32(255, 255, 255, alpha));
        }
        return tex;
    }

    static Texture2D RingTexture(int size, float inner, float outer, Color32 color)
    {
        var tex = Blank(size, size);
        Vector2 c = new(size / 2f, size / 2f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float r = (new Vector2(x + 0.5f, y + 0.5f) - c).magnitude;
            if (r >= inner && r <= outer) tex.SetPixel(x, y, color);
        }
        return tex;
    }

    static Texture2D FloorTexture(int seed) => FloorTexture(seed, new Color32(62, 56, 76, 255));

    /// Reja de hierro para cerrar carriles: barrotes verticales sobre fondo transparente.
    static Texture2D GateTexture()
    {
        var tex = Blank(16, 16);
        var bar = new Color32(150, 150, 170, 255);
        var dark = new Color32(40, 36, 52, 255);
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            bool rail = y == 2 || y == 13;
            bool barX = x % 4 == 1;
            if (rail || barX) tex.SetPixel(x, y, (x % 4 == 2 || y == 1 || y == 12) ? dark : bar);
        }
        return tex;
    }

    /// Elipse blanca de 14x5 bajo los pies; el color de equipo se aplica al dibujarla.
    static Texture2D RingEllipse()
    {
        const int w = 14, h = 5;
        var tex = Blank(w, h);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = (x + 0.5f - w / 2f) / (w / 2f), dy = (y + 0.5f - h / 2f) / (h / 2f);
            float r = dx * dx + dy * dy;
            if (r <= 1f && r >= 0.45f) tex.SetPixel(x, y, new Color32(255, 255, 255, 220));
        }
        return tex;
    }

    /// Losa de piedra con ruido suave y junta de 1 píxel arriba y a la izquierda.
    static Texture2D FloorTexture(int seed, Color32 baseColor)
    {
        var rng = new System.Random(seed);
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            int n = rng.Next(-5, 6);
            bool joint = x == 0 || y == 15;
            var c = joint ? new Color32(40, 36, 52, 255) : new Color32((byte)(baseColor.r + n), (byte)(baseColor.g + n), (byte)(baseColor.b + n), 255);
            tex.SetPixel(x, y, c);
        }
        int cx = rng.Next(3, 12), cy = rng.Next(3, 12);
        for (int i = 0; i < 3; i++) tex.SetPixel(cx + i, cy + (i % 2), new Color32(46, 42, 58, 255));
        return tex;
    }

    /// Bloque de muro: cara de ladrillo y borde superior claro para dar volumen visto desde arriba.
    static Texture2D WallTexture()
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        var top = new Color32(138, 126, 160, 255);
        var face = new Color32(96, 86, 118, 255);
        var mortar = new Color32(70, 62, 90, 255);
        var dark = new Color32(30, 24, 40, 255);
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            Color32 c;
            if (y == 0) c = dark;
            else if (y >= 12) c = top;
            else if (y == 4 || y == 8) c = mortar;
            else if ((y < 4 && x == 7) || (y > 4 && y < 8 && (x == 3 || x == 11)) || (y > 8 && y < 12 && x == 7)) c = mortar;
            else c = face;
            tex.SetPixel(x, y, c);
        }
        return tex;
    }

    static void MakeTile(string name, Sprite sprite, Tile.ColliderType collider)
    {
        string path = $"{TileDir}/{name}.asset";
        AssetDatabase.DeleteAsset(path);
        var tile = ScriptableObject.CreateInstance<Tile>();
        tile.sprite = sprite;
        tile.colliderType = collider;
        AssetDatabase.CreateAsset(tile, path);
    }

    // ---------- Datos ----------

    /// Con arte nuevo, la empuñadura queda en la mano: el centro del arma va a media longitud menos 0,15.
    static WeaponData MakeWeapon(string file, System.Action<WeaponData> fill) => MakeData<WeaponData>($"{WeaponDir}/{file}.asset", w =>
    {
        fill(w);
        if (IsNewArt(w.sprite)) w.holdDistance = w.sprite.bounds.extents.x - 0.15f;
    });

    const string NewArtDir = "Assets/_Game/Art";

    /// Sprite procesado por Tools/art_pipeline.py si existe; si no, el arte de programador.
    static Sprite Art(string relative, Sprite fallback)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{NewArtDir}/{relative}.png");
        return sprite != null ? sprite : fallback;
    }

    static bool IsNewArt(Sprite s) => s != null && !AssetDatabase.GetAssetPath(s).Contains("/Proto/");

    /// Fotogramas de una animación: Chars/<clase>/<anim>_0.png, _1.png...
    static Sprite[] Frames(string cls, string anim)
    {
        var list = new List<Sprite>();
        for (int i = 0; ; i++)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{NewArtDir}/Chars/{cls}/{anim}_{i}.png");
            if (s == null) break;
            list.Add(s);
        }
        return list.ToArray();
    }

    static void ApplyClassArt(ClassData c, string cls, Sprite fallback)
    {
        c.idleFrames = Frames(cls, "idle");
        c.walkFrames = Frames(cls, "walk");
        c.hurtFrames = Frames(cls, "hurt");
        c.deathFrames = Frames(cls, "death");
        // Solo estas 4 se enroscan bien en su dibujo; el resto gira 360 (voltereta) o da un salto (salto atrás).
        c.dodgeFrames = cls is "knight" or "paladin" or "rogue" or "samurai" ? Frames(cls, "roll") : new Sprite[0];
        c.bearIdleFrames = Frames(cls, "bear_idle");
        c.bearWalkFrames = Frames(cls, "bear_walk");
        c.portrait = AssetDatabase.LoadAssetAtPath<Sprite>($"{NewArtDir}/Chars/{cls}/portrait_0.png");
        c.body = c.idleFrames.Length > 0 ? c.idleFrames[0] : fallback;
    }
    static ClassData MakeClass(string file, System.Action<ClassData> fill) => MakeData($"{ClassDir}/{file}.asset", fill);

    /// Crea el asset o lo actualiza conservando su GUID, para no romper referencias.
    static T MakeData<T>(string path, System.Action<T> fill) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            fill(asset);
            AssetDatabase.CreateAsset(asset, path);
        }
        else
        {
            fill(asset);
            EditorUtility.SetDirty(asset);
        }
        return asset;
    }

    // ---------- Prefabs ----------

    static GameObject MakeEffect(string name, Sprite sprite, float lifetime, Color lightColor, float lightIntensity, float lightRadius)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder + 5;
        var effect = go.AddComponent<TimedEffect>();
        SetFloat(effect, "lifetime", lifetime);
        if (lightIntensity > 0f) AddLight(go, lightColor, lightIntensity, lightRadius);
        return SavePrefab(go, name);
    }

    /// Pone a un efecto los fotogramas Fx/Anim/<anim>_<i>.png, su duración y su escala. Sin fotogramas no cambia nada.
    static GameObject AnimateEffect(GameObject prefab, string anim, float lifetime, float scale)
    {
        var frames = new List<Sprite>();
        for (int i = 0; ; i++)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{NewArtDir}/Fx/Anim/{anim}_{i}.png");
            if (s == null) break;
            frames.Add(s);
        }
        if (prefab == null || frames.Count == 0) return prefab;
        var effect = prefab.GetComponent<TimedEffect>();
        SetArray(effect, "frames", frames.ToArray());
        SetFloat(effect, "lifetime", lifetime);
        prefab.GetComponent<SpriteRenderer>().sprite = frames[0];
        prefab.transform.localScale = Vector3.one * scale;
        EditorUtility.SetDirty(prefab);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    static Bullet MakeBullet(string name, Sprite sprite, GameObject hitEffect, Color glow)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder + 4;
        var bullet = go.AddComponent<Bullet>();
        Set(bullet, "hitEffect", hitEffect);
        AddLight(go, glow, 0.8f, 1.3f);
        return SavePrefab(go, name).GetComponent<Bullet>();
    }

    static GameObject MakeHeroPrefab(string name, ClassData[] classes, Sprite shieldSprite, Sprite flashSprite,
        GameObject blinkEffect, bool bot)
    {
        var root = new GameObject(name);
        var rb = root.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var col = root.AddComponent<CircleCollider2D>();
        col.radius = 0.3f;
        col.offset = new Vector2(0f, -0.2f);
        root.AddComponent<Health>();
        root.AddComponent<Energy>();

        var body = new GameObject("Body");
        body.transform.SetParent(root.transform, false);
        var bodySr = body.AddComponent<SpriteRenderer>();
        bodySr.sprite = classes[0].body;
        bodySr.sortingOrder = HeroOrder;

        var weaponGo = new GameObject("Weapon");
        weaponGo.transform.SetParent(root.transform, false);
        weaponGo.transform.localPosition = new Vector3(0f, -0.15f, 0f);
        var gunGo = new GameObject("Sprite");
        gunGo.transform.SetParent(weaponGo.transform, false);
        var gunSr = gunGo.AddComponent<SpriteRenderer>();
        gunSr.sortingOrder = HeroOrder + 1;
        var muzzle = new GameObject("Muzzle");
        muzzle.transform.SetParent(weaponGo.transform, false);
        var flashGo = new GameObject("Flash");
        flashGo.transform.SetParent(muzzle.transform, false);
        var flashSr = flashGo.AddComponent<SpriteRenderer>();
        flashSr.sprite = flashSprite;
        flashSr.sortingOrder = HeroOrder + 3;
        AddLight(flashGo, new Color(0.9f, 0.7f, 1f), 1.1f, 2f);
        var weapon = weaponGo.AddComponent<Weapon>();
        Set(weapon, "sprite", gunSr);
        Set(weapon, "muzzle", muzzle.transform);
        Set(weapon, "flash", flashSr);

        var ringGo = new GameObject("TeamRing");
        ringGo.transform.SetParent(root.transform, false);
        ringGo.transform.localPosition = new Vector3(0f, -0.47f, 0f);
        var ringSr = ringGo.AddComponent<SpriteRenderer>();
        ringSr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtDir}/team_ring.png");
        ringSr.sortingOrder = HeroOrder - 1;

        var shieldGo = new GameObject("Shield");
        shieldGo.transform.SetParent(root.transform, false);
        var shieldSr = shieldGo.AddComponent<SpriteRenderer>();
        shieldSr.sprite = shieldSprite;
        shieldSr.sortingOrder = HeroOrder + 2;

        // Al desconectarse el jugador su héroe sigue vivo para que un bot ocupe su puesto (RF-54).
        root.AddComponent<NetworkObject>().DontDestroyWithOwner = true;
        // Movimiento con autoridad del dueño: solo posición X e Y.
        var nt = root.AddComponent<NetworkTransform>();
        ConfigureTransform(nt, NetworkTransform.AuthorityModes.Owner);
        if (bot) root.AddComponent<BotBrain>();
        else
        {
            root.AddComponent<PlayerHeroInput>();
            root.AddComponent<NetworkInputProxy>();
        }
        var hero = root.AddComponent<HeroController>();
        SetBool(hero, "isBot", bot);
        SetArray(hero, "classes", classes);
        Set(hero, "body", body.transform);
        Set(hero, "bodyRenderer", bodySr);
        Set(hero, "weapon", weapon);
        Set(hero, "shieldVisual", shieldSr);
        Set(hero, "teamRing", ringSr);
        Set(hero, "blinkEffect", blinkEffect);
        return SavePrefab(root, name);
    }

    static GameObject MakeDummyPrefab(Sprite sprite)
    {
        var root = new GameObject("TrainingDummy");
        var box = root.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.6f, 0.9f);
        root.AddComponent<Health>();
        var visual = new GameObject("Sprite");
        visual.transform.SetParent(root.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder - 2;
        var dummy = root.AddComponent<TrainingDummy>();
        Set(dummy, "sprite", sr);
        return SavePrefab(root, "TrainingDummy");
    }

    static GameObject MakeTurretPrefab(Sprite sprite, Bullet shot)
    {
        var root = new GameObject("PracticeTurret");
        var box = root.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.8f, 0.8f);
        var sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder - 2;
        var turret = root.AddComponent<PracticeTurret>();
        Set(turret, "bullet", shot);
        AddLight(root, new Color(1f, 0.3f, 0.3f), 0.5f, 1.5f);
        return SavePrefab(root, "PracticeTurret");
    }

    static void AddLight(GameObject go, Color color, float intensity, float radius)
    {
        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightInnerRadius = 0f;
        light.pointLightOuterRadius = radius;
    }

    /// Estela que deja un proyectil pequeño para que se vea en plena pelea.
    static void AddTrail(GameObject go, Color color, float width, float time)
    {
        var trail = go.AddComponent<TrailRenderer>();
        trail.time = time;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        trail.sharedMaterial = TrailMaterial();
        trail.sortingOrder = HeroOrder + 3;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Material TrailMaterial()
    {
        const string path = PrefabDir + "/Estela.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    /// Proyectil pequeño: más grande, más luz y estela de su color.
    static Bullet Visible(Bullet b, float scale, Color color, float trailWidth = 0.16f)
    {
        var go = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(b));
        go.transform.localScale = Vector3.one * scale;
        var light = go.GetComponent<Light2D>();
        if (light != null) { light.intensity = 1.2f; light.pointLightOuterRadius = 1.6f; }
        if (go.GetComponent<TrailRenderer>() == null) AddTrail(go, color, trailWidth, 0.12f);
        var path = AssetDatabase.GetAssetPath(b);
        PrefabUtility.SaveAsPrefabAsset(go, path);
        PrefabUtility.UnloadPrefabContents(go);
        return AssetDatabase.LoadAssetAtPath<Bullet>(path);
    }

    static GameObject SavePrefab(GameObject go, string name)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetInt(Object target, string field, int value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetBool(Object target, string field, bool value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetColor(Object target, string field, Color value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).colorValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetFloat(Object target, string field, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArray(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        var prop = so.FindProperty(field);
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------- Escena ----------

    static readonly Vector2[] SpawnPositions =
    {
        new(-18, 11), new(18, 11), new(-18, -12), new(18, -12),
        new(-8, 0), new(8, 0), new(0, 11), new(0, -8),
        new(-8, -12), new(8, 11),
    };

    /// 12 puntos de runa: 2 por esquina y 4 en el centro (ERS 5.4, adaptado a la sala de pruebas).
    static readonly Vector2[] RunePositions =
    {
        new(-15, 9), new(-19, 6), new(15, 9), new(19, 6),
        new(-15, -10), new(-19, -7), new(15, -10), new(19, -7),
        new(-2, 2), new(2, 2), new(-2, -2), new(2, -2),
    };

    static void BuildScene(Sprite crosshair)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // NewScene descarga los assets recién creados en memoria: se recargan desde disco.
        var floorA = AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/floor_a.asset");
        var floorB = AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/floor_b.asset");
        var wall = AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/wall.asset");

        BuildTestRoom(floorA, floorB, wall);
        BuildFortress(floorA, floorB, wall);
        BuildColiseum(wall);

        // Red: NetworkManager con Unity Transport (UDP 7778) y la lista de prefabs.
        var netGo = new GameObject("NetworkManager");
        var net = netGo.AddComponent<NetworkManager>();
        var utp = netGo.AddComponent<UnityTransport>();
        net.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = utp,
            ConnectionApproval = true,
            TickRate = 30,
        };
        net.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/_Game/Data/NetworkPrefabs.asset"));
        utp.SetConnectionData("127.0.0.1", GameMenu.Port);

        Set(new GameObject("GameMenu").AddComponent<GameMenu>(), "matchPrefab", AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Match.prefab"));

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(18, 14, 26, 255);
        camGo.AddComponent<AudioListener>();
        var ppc = camGo.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = PixelArtImporter.PixelsPerUnit;
        ppc.refResolutionX = 480;
        ppc.refResolutionY = 270;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
        camGo.AddComponent<CameraFollow>();
        camGo.AddComponent<Hud>();

        var global = new GameObject("Global Light 2D").AddComponent<Light2D>();
        global.lightType = Light2D.LightType.Global;
        global.intensity = 0.8f;
        global.color = new Color(0.85f, 0.85f, 1f);

        var cross = new GameObject("Crosshair");
        var csr = cross.AddComponent<SpriteRenderer>();
        csr.sprite = crosshair;
        csr.sortingOrder = 100;
        cross.AddComponent<Crosshair>();

        EditorSceneManager.SaveScene(scene, MainScene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
    }

    // ---------- Mapas ----------

    class MapParts
    {
        public GameObject Root;
        public MapDefinition Map;
        public Tilemap Floor, Walls, Gates;
    }

    static MapParts MakeMap(string name, Vector2 offset, bool teams, bool withGates)
    {
        var m = new MapParts { Root = new GameObject(name) };
        m.Root.transform.position = offset;
        var grid = new GameObject("Grid").AddComponent<Grid>();
        grid.transform.SetParent(m.Root.transform, false);
        m.Floor = MakeTilemap(grid, "Floor", -10);
        m.Walls = MakeTilemap(grid, "Walls", 0);
        m.Walls.gameObject.AddComponent<TilemapCollider2D>();
        if (withGates)
        {
            m.Gates = MakeTilemap(grid, "Gates", 1);
            m.Gates.gameObject.AddComponent<TilemapCollider2D>();
        }
        var nav = grid.gameObject.AddComponent<GridNav>();
        Set(nav, "walls", m.Walls);
        if (m.Gates != null) Set(nav, "gates", m.Gates);
        m.Map = m.Root.AddComponent<MapDefinition>();
        var so = new SerializedObject(m.Map);
        so.FindProperty("mapName").stringValue = name;
        so.FindProperty("forTeams").boolValue = teams;
        so.FindProperty("nav").objectReferenceValue = nav;
        if (m.Gates != null) so.FindProperty("gates").objectReferenceValue = m.Gates.gameObject;
        so.ApplyModifiedPropertiesWithoutUndo();
        return m;
    }

    /// Puntos de aparición (con equipo) y de runas; los de carril se apagan con las rejas.
    static void FinishMap(MapParts m, (Vector2 pos, int team)[] spawns, Vector2[] runes, Vector2[] laneRunes)
    {
        var spawnRoot = new GameObject("SpawnPoints");
        spawnRoot.transform.SetParent(m.Root.transform, false);
        for (int i = 0; i < spawns.Length; i++)
        {
            var sp = new GameObject($"Spawn{i + 1}");
            sp.transform.SetParent(spawnRoot.transform, false);
            sp.transform.localPosition = spawns[i].pos;
            SetInt(sp.AddComponent<SpawnPoint>(), "team", spawns[i].team);
        }

        var runeRoot = new GameObject("RuneSpawner");
        runeRoot.transform.SetParent(m.Root.transform, false);
        var points = new List<Transform>();
        void AddPoint(Vector2 p, string prefix)
        {
            var rp = new GameObject($"{prefix}{points.Count + 1}");
            rp.transform.SetParent(runeRoot.transform, false);
            rp.transform.localPosition = p;
            points.Add(rp.transform);
        }
        foreach (var r in runes) AddPoint(r, "RunePoint");
        foreach (var r in laneRunes) AddPoint(r, "RunePointLane");
        var spawner = runeRoot.AddComponent<RuneSpawner>();
        Set(spawner, "runePrefab", AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Rune.prefab").GetComponent<Rune>());
        var pso = new SerializedObject(spawner);
        var arr = pso.FindProperty("points");
        arr.arraySize = points.Count;
        for (int i = 0; i < points.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
        pso.ApplyModifiedPropertiesWithoutUndo();
        Set(m.Map, "runes", spawner);
        Debug.Log($"[PrototypeSetup] {m.Root.name}: suelo={m.Floor.GetUsedTilesCount()} muros={m.Walls.GetUsedTilesCount()} puntos={spawns.Length} runas={points.Count}");
    }

    static void FillRoom(MapParts m, int x0, int y0, int width, int height, Tile floorA, Tile floorB, Tile wall, int seed)
    {
        var rng = new System.Random(seed);
        for (int x = x0; x < x0 + width; x++)
        for (int y = y0; y < y0 + height; y++)
        {
            var cell = new Vector3Int(x, y, 0);
            bool border = x == x0 || y == y0 || x == x0 + width - 1 || y == y0 + height - 1;
            if (border) m.Walls.SetTile(cell, wall);
            else m.Floor.SetTile(cell, rng.Next(5) == 0 ? floorB : floorA);
        }
    }

    static void Pillar(MapParts m, Tile wall, int x, int y)
    {
        for (int dx = 0; dx < 2; dx++)
        for (int dy = 0; dy < 2; dy++)
            PlaceWall(m.Walls, m.Floor, wall, x + dx, y + dy);
    }

    /// Sala de pruebas de 44x30 para todos contra todos (segundo mapa de TcT tras el Coliseo).
    static void BuildTestRoom(Tile floorA, Tile floorB, Tile wall)
    {
        var m = MakeMap("Sala de pruebas", Vector2.zero, false, false);
        FillRoom(m, -RoomWidth / 2, -RoomHeight / 2, RoomWidth, RoomHeight, floorA, floorB, wall, 7);
        foreach (var p in new[] { new Vector2Int(-12, 6), new Vector2Int(10, 6), new Vector2Int(-12, -8), new Vector2Int(14, -8) })
            Pillar(m, wall, p.x, p.y);
        for (int i = 0; i < 6; i++) { PlaceWall(m.Walls, m.Floor, wall, -4 + i, 9); PlaceWall(m.Walls, m.Floor, wall, -4, 9 - i); }
        for (int i = 0; i < 6; i++) { PlaceWall(m.Walls, m.Floor, wall, -1 + i, -11); PlaceWall(m.Walls, m.Floor, wall, 4, -11 + i); }
        FinishMap(m, SpawnPositions.Select(p => (p, -1)).ToArray(), RunePositions, new Vector2[0]);
        AddTestRoomProps(m);
        DecorTestRoom(m, wall);
    }

    /// Fortaleza partida (ERS 5.4): 110x70, base azul al oeste y roja al este, 3 carriles.
    /// Las rejas cierran los carriles norte y sur en 2v2 y 3v3.
    static void BuildFortress(Tile floorA, Tile floorB, Tile wall)
    {
        var blue = AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/floor_blue.asset");
        var red = AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/floor_red.asset");
        var gate = AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/gate.asset");
        var m = MakeMap("Fortaleza partida", new Vector2(200f, 0f), true, true);
        const int x0 = -55, y0 = -35, w = 110, h = 70;
        FillRoom(m, x0, y0, w, h, floorA, floorB, wall, 19);

        // Suelo de las bases con el color de cada equipo.
        for (int y = y0 + 1; y < y0 + h - 1; y++)
        {
            for (int x = -54; x <= -44; x++) m.Floor.SetTile(new Vector3Int(x, y, 0), blue);
            for (int x = 43; x <= 53; x++) m.Floor.SetTile(new Vector3Int(x, y, 0), red);
        }

        // Muros de las bases con una entrada por carril.
        bool BaseOpening(int y) => (y >= 22 && y <= 26) || (y >= -3 && y <= 2) || (y >= -27 && y <= -23);
        bool LaneOpening(int y) => (y >= 22 && y <= 26) || (y >= -27 && y <= -23);
        for (int y = y0 + 1; y < y0 + h - 1; y++)
        {
            foreach (int x in new[] { -43, 42 })
            {
                if (!BaseOpening(y)) PlaceWall(m.Walls, m.Floor, wall, x, y);
                else if (LaneOpening(y)) m.Gates.SetTile(new Vector3Int(x, y, 0), gate);
            }
        }

        // Separadores de carriles con 3 pasos; las rejas cierran los pasos en modos pequeños.
        bool SepOpening(int x) => (x >= -26 && x <= -23) || (x >= -2 && x <= 1) || (x >= 22 && x <= 25);
        for (int x = -42; x <= 41; x++)
        {
            foreach (int y in new[] { 12, -13 })
            {
                if (!SepOpening(x)) PlaceWall(m.Walls, m.Floor, wall, x, y);
                else m.Gates.SetTile(new Vector3Int(x, y, 0), gate);
            }
        }

        // Cobertura simétrica.
        foreach (var p in new[]
                 {
                     new Vector2Int(-30, 4), new Vector2Int(-30, -6), new Vector2Int(29, 4), new Vector2Int(29, -6),
                     new Vector2Int(-14, 6), new Vector2Int(13, -8), new Vector2Int(-14, -8), new Vector2Int(13, 6),
                     new Vector2Int(-32, 24), new Vector2Int(-10, 28), new Vector2Int(9, 20), new Vector2Int(30, 24),
                     new Vector2Int(-32, -25), new Vector2Int(-10, -29), new Vector2Int(9, -21), new Vector2Int(30, -25),
                 })
            Pillar(m, wall, p.x, p.y);

        // Bases: zona en la que el rival no entra y el propio equipo se cura.
        foreach (var (team, cx) in new[] { (0, -48.5f), (1, 48.5f) })
        {
            var b = new GameObject(team == 0 ? "BaseAzul" : "BaseRoja");
            b.transform.SetParent(m.Root.transform, false);
            b.transform.localPosition = new Vector3(cx, 0f, 0f);
            var tb = b.AddComponent<TeamBase>();
            SetInt(tb, "team", team);
            var so = new SerializedObject(tb);
            so.FindProperty("size").vector2Value = new Vector2(11f, 68f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var spawns = new List<(Vector2, int)>();
        foreach (int y in new[] { -8, -4, 0, 4, 8 })
        {
            spawns.Add((new Vector2(-50f, y + 0.5f), 0));
            spawns.Add((new Vector2(49f, y + 0.5f), 1));
        }
        var runes = new[] { new Vector2(-20, 0), new Vector2(19, 0), new Vector2(0, 7), new Vector2(0, -8) };
        var lanes = new[]
        {
            new Vector2(-20, 24), new Vector2(19, 24), new Vector2(0, 30), new Vector2(0, 18),
            new Vector2(-20, -25), new Vector2(19, -25), new Vector2(0, -31), new Vector2(0, -19),
        };
        FinishMap(m, spawns.ToArray(), runes, lanes);
        AddFortressProps(m);
        DecorFortress(m, wall);
    }

    static Tilemap MakeTilemap(Grid grid, string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(grid.transform, false);
        var map = go.AddComponent<Tilemap>();
        go.AddComponent<TilemapRenderer>().sortingOrder = order;
        return map;
    }

    static void PlaceWall(Tilemap walls, Tilemap floor, Tile wall, int x, int y)
    {
        var cell = new Vector3Int(x, y, 0);
        floor.SetTile(cell, null);
        walls.SetTile(cell, wall);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
