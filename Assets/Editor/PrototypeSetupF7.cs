using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Unity.Netcode;
using Unity.Netcode.Components;

/// F7 del generador: las 6 clases que faltan con sus 24 armas, cajas, cofres, esquirlas, orbes,
/// objetos de las habilidades (zona, cepo, torreta) y el mapa Coliseo en ruinas.
/// El arte sigue siendo de programador hasta que lleguen las hojas de docs/ARTE.md (prompts 9 a 14).
public static partial class PrototypeSetup
{
    static readonly Dictionary<char, Color32> ExtraPalette = new()
    {
        ['L'] = new Color32(70, 150, 80, 255),   // verde hoja
        ['l'] = new Color32(38, 96, 60, 255),    // verde oscuro
        ['D'] = new Color32(52, 40, 66, 255),    // sombra
        ['Z'] = new Color32(132, 232, 96, 255),  // veneno
        ['z'] = new Color32(62, 150, 70, 255),   // veneno en sombra
        ['S'] = new Color32(236, 236, 244, 255), // túnica blanca
        ['s'] = new Color32(176, 178, 204, 255), // túnica blanca en sombra
        ['A'] = new Color32(230, 136, 56, 255),  // naranja
        ['a'] = new Color32(168, 84, 36, 255),   // naranja en sombra
        ['X'] = new Color32(120, 84, 56, 255),   // cuero
        ['x'] = new Color32(84, 56, 40, 255),    // cuero en sombra
    };

    // ---------- Filas de arte de las armas nuevas ----------

    static readonly string[] HammerRows =
    {
        "..........OOOO",
        "..........OggO",
        "OOOOOOOOOOOggO",
        "OTTTTTTTTTOggO",
        "OOOOOOOOOOOggO",
        "..........OggO",
        "..........OOOO",
    };

    static readonly string[] DaggerRows =
    {
        ".O.......",
        "OYOOOOOO.",
        "OYOGGGGGO",
        "OYOOOOOO.",
        ".O.......",
    };

    static readonly string[] CurvedRows =
    {
        "........OO..",
        ".O....OOGO..",
        "OYOOOOGGGO..",
        "OYOGGGGGO...",
        ".O.OOOOO....",
    };

    static readonly string[] BowRows =
    {
        "..OO....",
        ".OTO....",
        "OTO.....",
        "OTWWWWWW",
        "OTO.....",
        ".OTO....",
        "..OO....",
    };

    static readonly string[] CrossbowRows =
    {
        "....OOO.....",
        "....OTO.....",
        "OOOOOTOOOOOO",
        "OTTTTTTTTggO",
        "OOOOOTOOOOOO",
        "....OTO.....",
        "....OOO.....",
    };

    static readonly string[] SkullRows =
    {
        "OOOOOO.OOOO.",
        "OTTTTTOOWWWO",
        "OTTTTTOWVWVW",
        "OOOOOOOWWWWO",
        ".......OWOWO",
    };

    static readonly string[] BookRows =
    {
        "OOOOOOOO",
        "ODDDDDDO",
        "ODMMMMDO",
        "ODMDDMDO",
        "ODMMMMDO",
        "ODDDDDDO",
        "OOOOOOOO",
    };

    static readonly string[] CenserRows =
    {
        ".........OOO.",
        "OOOOOOOOOOYO.",
        "OTTTTTTTOYYYO",
        "OOOOOOOOOYWYO",
        ".........OYO.",
        "..........O..",
    };

    static readonly string[] PistolRows =
    {
        "OOOOOOOOO",
        "OgggggggO",
        "OOXXOOOOO",
        ".OXXO....",
        ".OOOO....",
    };

    static readonly string[] ShotgunRows =
    {
        "OOOOOOOOOOOOOO",
        "OXXXXXggggggggO",
        "OXXOOOOOOOOOOOO",
        "OXO...........",
        "OOO...........",
    };

    static readonly string[] SmgRows =
    {
        "OOOOOOOOOOOO",
        "OgggggggggggO",
        "OOOgOOgOOOOOO",
        "..OgO.OgO....",
        "..OOO.OOO....",
    };

    static readonly string[] CannonRows =
    {
        "...OOOOOOOOO.",
        "OOOAAAAAAAAAO",
        "OAAAgggggggAO",
        "OOOAAAAAAAAAO",
        "...OOOOOOOOO.",
    };

    static readonly string[] ArrowRows = { "........O.", "OOOOOOOOWO", "........O." };
    static readonly string[] PelletRows = { "OO", "OO" };
    static readonly string[] SmallBulletRows = { ".OO.", "OYYO", ".OO." };

    static readonly string[] CrateRows =
    {
        "OOOOOOOOOOOOOO",
        "OXXXXXXXXXXXXO",
        "OXxOOOOOOOOxXO",
        "OXOxXXXXXXxOXO",
        "OXOXxXXXXxXOXO",
        "OXOXXxXXxXXOXO",
        "OXOXXXxxXXXOXO",
        "OXOXXXxxXXXOXO",
        "OXOXXxXXxXXOXO",
        "OXOXxXXXXxXOXO",
        "OXOxXXXXXXxOXO",
        "OXxOOOOOOOOxXO",
        "OXXXXXXXXXXXXO",
        "OOOOOOOOOOOOOO",
    };

    static readonly string[] ChestClosedRows =
    {
        "..OOOOOOOOOOOO..",
        ".OXXXXXXXXXXXXO.",
        "OXXXXXXXXXXXXXXO",
        "OYYYYYYYYYYYYYYO",
        "OXXXXXXOOXXXXXXO",
        "OXXXXXOYYOXXXXXO",
        "OXXXXXOYYOXXXXXO",
        "OXXXXXXOOXXXXXXO",
        "OxxxxxxxxxxxxxxO",
        "OYYYYYYYYYYYYYYO",
        "OOOOOOOOOOOOOOOO",
    };

    static readonly string[] ChestOpenRows =
    {
        "..OOOOOOOOOOOO..",
        ".OxxxxxxxxxxxxO.",
        "OOOOOOOOOOOOOOOO",
        "ODDDDDDDDDDDDDDO",
        "OXXXXXXXXXXXXXXO",
        "OXXXXXXXXXXXXXXO",
        "OXXXXXXXXXXXXXXO",
        "OXXXXXXXXXXXXXXO",
        "OxxxxxxxxxxxxxxO",
        "OYYYYYYYYYYYYYYO",
        "OOOOOOOOOOOOOOOO",
    };

    static readonly string[] ShardRows =
    {
        "...O...",
        "..OCO..",
        ".OCWCO.",
        "OCCWCcO",
        ".OCCcO.",
        "..OcO..",
        "...O...",
    };

    static readonly string[] OrbRows =
    {
        "..OOO..",
        ".ORRRO.",
        "ORWRRRO",
        "ORRRRRO",
        "ORRRRbO",
        ".ORRbO.",
        "..OOO..",
    };

    static readonly string[] TrapRows =
    {
        "O.O.O.O.O",
        "OgOgOgOgO",
        "OgggggggO",
        "OOOOOOOOO",
    };

    static Sprite Recolor(string name, string[] rows, string from, string to)
    {
        var mapped = new string[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var chars = rows[i].ToCharArray();
            for (int c = 0; c < chars.Length; c++)
            {
                int k = from.IndexOf(chars[c]);
                if (k >= 0) chars[c] = to[k];
            }
            mapped[i] = new string(chars);
        }
        return SpriteFromRows(name, mapped);
    }

    static Texture2D Disk(int size, Color32 color)
    {
        var tex = Blank(size, size);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
            if (d > r) continue;
            var c = color;
            c.a = (byte)(d > r - 1.5f ? 255 : color.a);
            tex.SetPixel(x, y, c);
        }
        return tex;
    }

    /// Crea arte, objetos de red, armas y las 6 clases nuevas. Devuelve las clases en el orden de las teclas 3 a 8.
    static ClassData[] MakeF7Content(Sprite knightBody, Sprite mageBody, GameObject spark, GameObject slash, GameObject blast,
        Bullet waveBullet, Bullet turretShot, Sprite turretSprite, Sprite boltSprite, Sprite arcaneOrbSprite, Sprite arcaneStaffSprite)
    {
        foreach (var kv in ExtraPalette) Palette[kv.Key] = kv.Value;

        // Cuerpos provisionales: los del Caballero y el Mago con otros colores.
        var paladinBody = Recolor("paladin", KnightRows, "Bb", "SY");
        var rogueBody = Recolor("rogue", MageRows, "PpYK", "DlxK");
        var huntressBody = Recolor("huntress", MageRows, "PpY", "LlX");
        var witchBody = Recolor("witch", MageRows, "PpYW", "DDZz");
        var priestBody = Recolor("priest", MageRows, "PpW", "SsY");
        var engineerBody = Recolor("engineer", KnightRows, "HhBbV", "XxAaD");

        // Armas
        var hammerS = SpriteFromRows("hammer", HammerRows);
        var maceS = Recolor("mace", HammerRows, "g", "Y");
        var warHammerS = Recolor("war_hammer", HammerRows, "gT", "hX");
        var duskHammerS = Recolor("dusk_hammer", HammerRows, "gT", "AY");
        var daggerS = SpriteFromRows("dagger", DaggerRows);
        var poisonDaggerS = Recolor("poison_dagger", DaggerRows, "G", "Z");
        var curvedS = SpriteFromRows("curved_blade", CurvedRows);
        var fangS = Recolor("midnight_fang", CurvedRows, "GY", "MD");
        var bowS = SpriteFromRows("short_bow", BowRows);
        var crossbowS = SpriteFromRows("crossbow", CrossbowRows);
        var longbowS = Recolor("long_bow", BowRows, "T", "x");
        var hawkBowS = Recolor("hawk_bow", BowRows, "T", "Y");
        var cursedWandS = Recolor("cursed_wand", LightningWandRows, "YW", "ZD");
        var shadowScepterS = Recolor("shadow_scepter", ArcaneStaffRows, "MT", "DD");
        var skullS = SpriteFromRows("plague_skull", SkullRows);
        var bookS = SpriteFromRows("void_grimoire", BookRows);
        var lightScepterS = Recolor("light_scepter", ArcaneStaffRows, "M", "Y");
        var silverStaffS = Recolor("silver_staff", ArcaneStaffRows, "MT", "Wh");
        var censerS = SpriteFromRows("censer", CenserRows);
        var relicS = Recolor("dawn_relic", CenserRows, "Y", "W");
        var pistolS = SpriteFromRows("pistol", PistolRows);
        var shotgunS = SpriteFromRows("shotgun", ShotgunRows);
        var smgS = SpriteFromRows("smg", SmgRows);
        var cannonS = SpriteFromRows("bounce_cannon", CannonRows);

        // Proyectiles
        var arrow = MakeBullet("Flecha", SpriteFromRows("arrow", ArrowRows), spark, new Color(1f, 0.9f, 0.7f));
        SetFloat(arrow, "lifetime", 1.2f);
        var bulletSmall = MakeBullet("Bala", SpriteFromRows("small_bullet", SmallBulletRows), spark, new Color(1f, 0.85f, 0.4f));
        SetFloat(bulletSmall, "lifetime", 1f);
        var pellet = MakeBullet("Perdigon", SpriteFromRows("pellet", PelletRows), spark, new Color(1f, 0.8f, 0.4f));
        SetFloat(pellet, "lifetime", 0.45f);
        var poisonOrb = MakeBullet("OrbeVeneno", Art("Fx/poison_orb", Recolor("poison_orb", ArcaneOrbRows, "MP", "Zz")), spark, new Color(0.5f, 1f, 0.4f));
        var shadowOrb = MakeBullet("OrbeSombra", Art("Fx/shadow_orb", Recolor("shadow_orb", MeteorRows, "NnY", "MDP")), spark, new Color(0.6f, 0.3f, 1f));
        SetFloat(shadowOrb, "lifetime", 2.2f);
        var lightBolt = MakeBullet("RayoLuz", Recolor("light_bolt", BoltRows, "Y", "W"), spark, new Color(1f, 1f, 0.8f));
        SetFloat(lightBolt, "lifetime", 0.9f);
        var bounceBall = MakeBullet("BalaRebote", Recolor("bounce_ball", SmallBulletRows, "Y", "A"), spark, new Color(1f, 0.6f, 0.3f));
        SetFloat(bounceBall, "lifetime", 2.2f);
        arrow = Visible(arrow, 1.5f, new Color(1f, 0.95f, 0.8f));
        bulletSmall = Visible(bulletSmall, 1.5f, new Color(1f, 0.85f, 0.4f));
        pellet = Visible(pellet, 1.4f, new Color(1f, 0.8f, 0.4f), 0.1f);
        bounceBall = Visible(bounceBall, 1.4f, new Color(1f, 0.6f, 0.3f));

        // Objetos de red de las habilidades
        var consecration = MakeZonePrefab("ZonaConsagracion", Disk(80, new Color32(255, 224, 120, 90)), 2.5f, 3f, 1, 1, 0, "Fx/consecration");
        var plagueCloud = MakeZonePrefab("NubeVeneno", Disk(52, new Color32(120, 230, 90, 90)), 1.6f, 3f, 0, 0, 2, "Fx/poison_cloud");
        var arrowRain = MakeZonePrefab("LluviaFlechas", Disk(64, new Color32(220, 210, 190, 80)), 2f, 3f, 0, 1, 0);
        var trap = MakeTrapPrefab(Art("Fx/trap", SpriteFromRows("trap", TrapRows)));
        var turret = MakeEngineerTurretPrefab(Art("Fx/turret", turretSprite), bulletSmall);
        var drainFx = MakeEffect("DrenarFx", Recolor("drain_fx", SparkRows, "YWN", "ZZz"), 0.35f, new Color(0.5f, 1f, 0.4f), 1f, 1.2f);
        var aegisFx = MakeEffect("EgidaFx", Art("Fx/aegis", SpriteFromTexture("aegis_ring", RingTexture(24, 8f, 11f, Palette['Y']))), 0.5f, new Color(1f, 0.9f, 0.5f), 1.2f, 1.8f);

        // Cajas, cofres, esquirlas y orbes
        var crateS = SpriteFromRows("crate", CrateRows);
        MakeCratePrefab(Art("Fx/crate", crateS), Art("Fx/crate_cracked", crateS));
        MakeCratePrefab("Barrel", Art("Fx/barrel", Art("Fx/crate", crateS)), Art("Fx/barrel_cracked", Art("Fx/crate_cracked", crateS)), true, blast);
        var chestClosed = Art("Fx/chest", SpriteFromRows("chest_closed", ChestClosedRows));
        var chestOpen = Art("Fx/chest_open", SpriteFromRows("chest_open", ChestOpenRows));
        MakeChestPrefab("Chest", chestClosed, chestOpen, false);
        MakeChestPrefab("CentralChest", Art("Fx/central_chest", Recolor("central_chest_closed", ChestClosedRows, "Xx", "Aa")),
            Art("Fx/central_chest_open", Recolor("central_chest_open", ChestOpenRows, "Xx", "Aa")), true);
        MakePickupPrefab("Shard", Art("Fx/shard", SpriteFromRows("shard", ShardRows)), PickupKind.Esquirla, new Color(0.5f, 0.85f, 1f));
        MakePickupPrefab("HealthOrb", Art("Fx/health_orb", SpriteFromRows("health_orb", OrbRows)), PickupKind.OrbeVida, new Color(1f, 0.35f, 0.35f));
        MakePickupPrefab("EnergyOrb", Art("Fx/energy_orb", Recolor("energy_orb", OrbRows, "Rb", "Cc")), PickupKind.OrbeEnergia, new Color(0.4f, 0.7f, 1f));

        // Proyectiles y objetos de las habilidades nuevas (sección 10 de docs/CLASES.md).
        var f9 = MakeF9Parts(spark, blast);

        // ---------- Paladina ----------
        var p1 = MakeWeapon("martillo_hierro", w =>
        {
            w.displayName = "Martillo de hierro"; w.sprite = Art("Weapons/martillo_hierro", hammerS); w.holdDistance = 0.5f;
            w.melee = true; w.damage = 3; w.attacksPerSecond = 1.6f; w.meleeRange = 1.5f; w.meleeArcDegrees = 200f;
            w.slashEffect = slash; w.shake = 0.09f;
        });
        var p2 = MakeWeapon("maza_bendita", w =>
        {
            w.displayName = "Maza bendita"; w.sprite = Art("Weapons/maza_bendita", maceS); w.holdDistance = 0.5f;
            w.melee = true; w.damage = 3; w.attacksPerSecond = 2f; w.meleeRange = 1.4f; w.meleeArcDegrees = 160f;
            w.healEveryHits = 3; w.slashEffect = slash; w.shake = 0.08f;
        });
        var p3 = MakeWeapon("martillo_guerra", w =>
        {
            w.displayName = "Martillo de guerra"; w.sprite = Art("Weapons/martillo_guerra", warHammerS); w.holdDistance = 0.55f;
            w.melee = true; w.damage = 4; w.attacksPerSecond = 1.5f; w.meleeRange = 1.6f; w.meleeArcDegrees = 180f;
            w.stunSeconds = 0.3f; w.slashEffect = slash; w.shake = 0.11f;
        });
        var p4 = MakeWeapon("martillo_ocaso", w =>
        {
            w.displayName = "Martillo del Ocaso"; w.sprite = Art("Weapons/martillo_ocaso", duskHammerS); w.holdDistance = 0.55f;
            w.melee = true; w.damage = 4; w.attacksPerSecond = 1.8f; w.meleeRange = 1.6f; w.meleeArcDegrees = 180f;
            w.slashEffect = slash; w.shake = 0.12f;
            w.special = WeaponSpecial.RayoAlGolpear; w.specialDamage = 2; w.specialRadius = 1.4f; w.specialEffect = blast;
        });
        var paladin = MakeClass("paladina", c =>
        {
            c.displayName = "Paladina"; c.role = "Tanque y apoyo"; ApplyClassArt(c, "paladin", paladinBody);
            c.maxHealth = 8; c.maxShield = 5; c.maxEnergy = 150; c.moveSpeed = 5.3f;
            c.rollDodge = true;
            c.weapons = Unlocks(p1, p2, p3, p4);
            c.skill = ClassSkill.MartilloSagrado; c.skillName = "Martillo sagrado"; c.skillCooldown = 16f; c.skillDuration = 0f;
            c.skillValue = 3f; c.skillPrefab = null; c.skillEffect = f9.HolyFx;
            c.passive = "Aura: los aliados cercanos recargan escudo un 50% antes.";
        });

        // ---------- Pícara ----------
        var r1 = MakeWeapon("dagas_gemelas", w =>
        {
            w.displayName = "Dagas gemelas"; w.sprite = Art("Weapons/dagas_gemelas", daggerS); w.holdDistance = 0.35f;
            w.melee = true; w.damage = 1; w.attacksPerSecond = 6f; w.meleeRange = 1.15f; w.meleeArcDegrees = 100f;
            w.slashEffect = slash; w.shake = 0.03f;
        });
        var r2 = MakeWeapon("dagas_venenosas", w =>
        {
            w.displayName = "Dagas venenosas"; w.sprite = Art("Weapons/dagas_venenosas", poisonDaggerS); w.holdDistance = 0.35f;
            w.melee = true; w.damage = 1; w.attacksPerSecond = 5f; w.meleeRange = 1.15f; w.meleeArcDegrees = 100f;
            w.poisonDamage = 2; w.poisonSeconds = 2f; w.slashEffect = slash; w.shake = 0.03f;
        });
        var r3 = MakeWeapon("hojas_curvas", w =>
        {
            w.displayName = "Hojas curvas"; w.sprite = Art("Weapons/hojas_curvas", curvedS); w.holdDistance = 0.4f;
            w.melee = true; w.damage = 2; w.attacksPerSecond = 4f; w.meleeRange = 1.5f; w.meleeArcDegrees = 150f;
            w.slashEffect = slash; w.shake = 0.05f;
        });
        var r4 = MakeWeapon("colmillos_medianoche", w =>
        {
            w.displayName = "Colmillos de Medianoche"; w.sprite = Art("Weapons/colmillos_medianoche", fangS); w.holdDistance = 0.4f;
            w.melee = true; w.damage = 2; w.attacksPerSecond = 5f; w.meleeRange = 1.45f; w.meleeArcDegrees = 140f;
            w.poisonDamage = 2; w.poisonSeconds = 2f; w.slashEffect = slash; w.shake = 0.05f;
            w.special = WeaponSpecial.BajaRecargaHabilidad;
        });
        var rogue = MakeClass("picara", c =>
        {
            c.displayName = "Pícara"; c.role = "Daño cuerpo a cuerpo"; ApplyClassArt(c, "rogue", rogueBody);
            c.maxHealth = 6; c.maxShield = 4; c.maxEnergy = 150; c.moveSpeed = 6f;
            c.rollDodge = true;
            c.weapons = Unlocks(r1, r2, r3, r4);
            c.skill = ClassSkill.Sombra; c.skillName = "Sombra"; c.skillCooldown = 12f; c.skillDuration = 5f;
            c.passive = "Puñalada: +50% de daño por la espalda.";
        });

        // ---------- Cazadora ----------
        var h1 = MakeWeapon("arco_corto", w =>
        {
            w.displayName = "Arco corto"; w.sprite = Art("Weapons/arco_corto", bowS); w.holdDistance = 0.35f;
            w.damage = 4; w.chargeTime = 1f; w.chargeMinDamage = 2; w.attacksPerSecond = 3f; w.energyCost = 1;
            w.projectile = arrow; w.projectileSpeed = 20f; w.spreadDegrees = 1f; w.recoil = 0.05f; w.shake = 0.04f;
        });
        var h2 = MakeWeapon("ballesta", w =>
        {
            w.displayName = "Ballesta"; w.sprite = Art("Weapons/ballesta", crossbowS); w.holdDistance = 0.4f;
            w.damage = 3; w.attacksPerSecond = 1.6f; w.energyCost = 2; w.pierceCount = 1;
            w.projectile = arrow; w.projectileSpeed = 20f; w.spreadDegrees = 1f; w.recoil = 0.1f; w.shake = 0.06f;
        });
        var h3 = MakeWeapon("arco_largo", w =>
        {
            w.displayName = "Arco largo"; w.sprite = Art("Weapons/arco_largo", longbowS); w.holdDistance = 0.35f;
            w.damage = 7; w.chargeTime = 2f; w.chargeMinDamage = 3; w.attacksPerSecond = 2f; w.energyCost = 2;
            w.projectile = arrow; w.projectileSpeed = 21f; w.spreadDegrees = 0.5f; w.recoil = 0.06f; w.shake = 0.06f;
        });
        var h4 = MakeWeapon("arco_halcon", w =>
        {
            w.displayName = "Arco del Halcón"; w.sprite = Art("Weapons/arco_halcon", hawkBowS); w.holdDistance = 0.35f;
            w.damage = 5; w.chargeTime = 1.2f; w.chargeMinDamage = 3; w.attacksPerSecond = 3f; w.energyCost = 2;
            w.chainCount = 1; w.chainRange = 5f;
            w.projectile = arrow; w.projectileSpeed = 18f; w.spreadDegrees = 1f; w.recoil = 0.05f; w.shake = 0.05f;
        });
        var huntress = MakeClass("cazadora", c =>
        {
            c.displayName = "Cazadora"; c.role = "Daño a distancia"; ApplyClassArt(c, "huntress", huntressBody);
            c.maxHealth = 6; c.maxShield = 4; c.maxEnergy = 180; c.moveSpeed = 5.8f;
            c.weapons = Unlocks(h1, h2, h3, h4);
            c.skill = ClassSkill.Cepo; c.skillName = "Cepo"; c.skillCooldown = 10f;
            c.skillPrefab = trap;
            c.passive = "Rastro: pendiente del minimapa (RF-35).";
        });

        // ---------- Bruja ----------
        var b1 = MakeWeapon("varita_maldita", w =>
        {
            w.displayName = "Varita maldita"; w.sprite = Art("Weapons/varita_maldita", cursedWandS); w.holdDistance = 0.35f;
            w.damage = 2; w.attacksPerSecond = 3f; w.energyCost = 2; w.poisonDamage = 1; w.poisonSeconds = 2f;
            w.projectile = poisonOrb; w.projectileSpeed = 14f; w.spreadDegrees = 2f; w.recoil = 0.05f; w.shake = 0.03f;
        });
        var b2 = MakeWeapon("cetro_sombras", w =>
        {
            w.displayName = "Cetro de sombras"; w.sprite = Art("Weapons/cetro_sombras", shadowScepterS); w.holdDistance = 0.4f;
            w.damage = 4; w.attacksPerSecond = 1.3f; w.energyCost = 6;
            w.projectile = shadowOrb; w.projectileSpeed = 6.5f; w.spreadDegrees = 1f; w.recoil = 0.1f; w.shake = 0.07f;
        });
        var b3 = MakeWeapon("calavera_plaga", w =>
        {
            w.displayName = "Calavera de plaga"; w.sprite = Art("Weapons/calavera_plaga", skullS); w.holdDistance = 0.35f;
            w.damage = 1; w.attacksPerSecond = 1.5f; w.energyCost = 6; w.zoneOnHit = plagueCloud.GetComponent<SkillZone>();
            w.projectile = poisonOrb; w.projectileSpeed = 10f; w.spreadDegrees = 2f; w.recoil = 0.06f; w.shake = 0.05f;
        });
        var b4 = MakeWeapon("grimorio_vacio", w =>
        {
            w.displayName = "Grimorio del Vacío"; w.sprite = Art("Weapons/grimorio_vacio", bookS); w.holdDistance = 0.35f;
            w.damage = 2; w.attacksPerSecond = 3f; w.energyCost = 4; w.homingDegrees = 260f; w.poisonDamage = 1; w.poisonSeconds = 1f;
            w.projectile = shadowOrb; w.projectileSpeed = 9f; w.spreadDegrees = 6f; w.recoil = 0.05f; w.shake = 0.04f;
        });
        var witch = MakeClass("bruja", c =>
        {
            c.displayName = "Bruja"; c.role = "Daño en el tiempo"; ApplyClassArt(c, "witch", witchBody);
            c.maxHealth = 5; c.maxShield = 4; c.maxEnergy = 220; c.energyRegenPerSecond = 2.5f; c.moveSpeed = 5.5f;
            c.weapons = Unlocks(b1, b2, b3, b4);
            c.skill = ClassSkill.DrenarVida; c.skillName = "Drenar vida"; c.skillCooldown = 12f; c.skillDuration = 2f; c.skillValue = 6f;
            c.skillEffect = drainFx;
            c.passive = "Contagio: un rival envenenado que muere envenena a los cercanos.";
        });

        // ---------- Sacerdotisa ----------
        var s1 = MakeWeapon("cetro_luz", w =>
        {
            w.displayName = "Cetro de luz"; w.sprite = Art("Weapons/cetro_luz", lightScepterS); w.holdDistance = 0.4f;
            w.damage = 2; w.attacksPerSecond = 2.6f; w.energyCost = 2; w.healAllies = 1;
            w.projectile = lightBolt; w.projectileSpeed = 14f; w.spreadDegrees = 2f; w.recoil = 0.05f; w.shake = 0.03f;
        });
        var s2 = MakeWeapon("baculo_plata", w =>
        {
            w.displayName = "Báculo de plata"; w.sprite = Art("Weapons/baculo_plata", silverStaffS); w.holdDistance = 0.4f;
            w.damage = 1; w.attacksPerSecond = 8f; w.energyCost = 1; w.healAllies = 1;
            w.projectile = lightBolt; w.projectileSpeed = 22f; w.spreadDegrees = 1f; w.recoil = 0.02f; w.shake = 0.01f;
        });
        var s3 = MakeWeapon("incensario", w =>
        {
            w.displayName = "Incensario"; w.sprite = Art("Weapons/incensario", censerS); w.holdDistance = 0.4f;
            w.melee = true; w.damage = 2; w.attacksPerSecond = 1.5f; w.energyCost = 3; w.meleeRange = 2.2f; w.meleeArcDegrees = 360f;
            w.healAllies = 1; w.slashEffect = slash; w.shake = 0.05f;
        });
        var s4 = MakeWeapon("reliquia_alba", w =>
        {
            w.displayName = "Reliquia del Alba"; w.sprite = Art("Weapons/reliquia_alba", relicS); w.holdDistance = 0.4f;
            w.damage = 2; w.attacksPerSecond = 3f; w.energyCost = 3; w.healAllies = 1;
            w.projectile = lightBolt; w.projectileSpeed = 15f; w.spreadDegrees = 2f; w.recoil = 0.05f; w.shake = 0.04f;
            w.special = WeaponSpecial.CadaNDisparos; w.specialProjectile = waveBullet; w.specialDamage = 2; w.specialSpeed = 12f; w.specialEvery = 3;
        });
        var priest = MakeClass("sacerdote", c =>
        {
            c.displayName = "Sacerdotisa"; c.role = "Apoyo"; ApplyClassArt(c, "priest", priestBody);
            c.maxHealth = 6; c.maxShield = 5; c.maxEnergy = 240; c.energyRegenPerSecond = 2.5f; c.moveSpeed = 5.5f;
            c.weapons = Unlocks(s1, s2, s3, s4);
            c.skill = ClassSkill.Egida; c.skillName = "Égida"; c.skillCooldown = 10f; c.skillValue = 4f;
            c.skillEffect = aegisFx;
            c.passive = "Fe: cura 1 cada vez que su equipo hace una baja.";
        });

        // ---------- Ingeniero ----------
        var e1 = MakeWeapon("pistola", w =>
        {
            w.displayName = "Pistola"; w.sprite = Art("Weapons/pistola", pistolS); w.holdDistance = 0.35f;
            w.damage = 1; w.attacksPerSecond = 6f; w.energyCost = 0;
            w.projectile = bulletSmall; w.projectileSpeed = 18f; w.spreadDegrees = 4f; w.recoil = 0.06f; w.shake = 0.03f;
        });
        var e2 = MakeWeapon("escopeta", w =>
        {
            w.displayName = "Escopeta"; w.sprite = Art("Weapons/escopeta", shotgunS); w.holdDistance = 0.45f;
            w.damage = 1; w.attacksPerSecond = 1.6f; w.energyCost = 3; w.projectileCount = 5;
            w.projectile = pellet; w.projectileSpeed = 16f; w.spreadDegrees = 18f; w.recoil = 0.15f; w.shake = 0.1f;
        });
        var e3 = MakeWeapon("subfusil", w =>
        {
            w.displayName = "Subfusil"; w.sprite = Art("Weapons/subfusil", smgS); w.holdDistance = 0.4f;
            w.damage = 1; w.attacksPerSecond = 12f; w.energyCost = 1;
            w.projectile = bulletSmall; w.projectileSpeed = 19f; w.spreadDegrees = 8f; w.recoil = 0.05f; w.shake = 0.02f;
        });
        var e4 = MakeWeapon("canon_rebote", w =>
        {
            w.displayName = "Cañón de rebote"; w.sprite = Art("Weapons/canon_rebote", cannonS); w.holdDistance = 0.45f;
            w.damage = 3; w.attacksPerSecond = 2f; w.energyCost = 4; w.wallBounces = 3;
            w.projectile = bounceBall; w.projectileSpeed = 14f; w.spreadDegrees = 2f; w.recoil = 0.14f; w.shake = 0.08f;
        });
        var engineer = MakeClass("ingeniero", c =>
        {
            c.displayName = "Ingeniero"; c.role = "Daño a distancia"; ApplyClassArt(c, "engineer", engineerBody);
            c.maxHealth = 6; c.maxShield = 4; c.maxEnergy = 200; c.moveSpeed = 5.5f;
            c.weapons = Unlocks(e1, e2, e3, e4);
            c.skill = ClassSkill.Torreta; c.skillName = "Torreta"; c.skillCooldown = 18f; c.skillDuration = 6f;
            c.skillPrefab = turret;
            c.passive = "Chatarrero: los orbes de energía le dan el doble.";
        });

        // Habilidades cortas Q y E de las 8 clases (docs/CLASES.md, sección 9).
        var puff = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/BlinkPuff.prefab");
        var knightC = AssetDatabase.LoadAssetAtPath<ClassData>($"{ClassDir}/caballero.asset");
        var mageC = AssetDatabase.LoadAssetAtPath<ClassData>($"{ClassDir}/mago.asset");
        Minis(knightC,
            Mini(MiniSkill.Carga, "Carga", 12f, "Corre hasta el rival más cercano a la mira (hasta 6 casillas): 1 de daño y 0,7 s aturdido.", slash),
            Mini(MiniSkill.GritoDeGuerra, "Grito de guerra", 14f, "Él y los aliados a 4 casillas ganan 2 de escudo extra y un 25% de velocidad 3 s.", aegisFx));
        Minis(mageC,
            Mini(MiniSkill.BolaFuego, "Bola de fuego", 7f, "Explota al chocar: 3 de daño en 1,5 casillas y quema 2 en 2 s.", null, f9.Fireball.gameObject),
            Mini(MiniSkill.Congelacion, "Congelación", 12f, "Los rivales en 2,5 casillas alrededor de la mira (hasta 6) quedan inmovilizados 1,5 s.", f9.FreezeFx));
        Minis(paladin,
            Mini(MiniSkill.Juicio, "Juicio", 8f, "Salta 3 casillas; al caer hace 2 y aturde 0,5 s en 1,6 casillas.", blast),
            Mini(MiniSkill.Bendicion, "Bendición", 14f, "Cura 2 y hace inmunes a los golpes 1 s a ella y a los aliados a 4 casillas.", aegisFx));
        Minis(rogue,
            Mini(MiniSkill.PasoSombrio, "Paso sombrío", 6f, "Salta 3,5 casillas hacia la mira.", null),
            Mini(MiniSkill.HojaEnvenenada, "Hoja envenenada", 12f, "Sus 3 golpes siguientes envenenan 3 en 3 s.", drainFx));
        Minis(huntress,
            Mini(MiniSkill.DisparoLetal, "Disparo letal", 20f, "Carga 1,2 s andando a media velocidad. Mata si el rival tiene la mitad de vida o menos; si no, lo deja con 1 y sin escudo.", null, f9.LethalArrow.gameObject),
            Mini(MiniSkill.LluviaFlechas, "Lluvia de flechas", 14f, "Zona de 2 casillas en la mira (hasta 6) que hace 1 por segundo durante 3 s.", null, arrowRain));
        Minis(witch,
            Mini(MiniSkill.CharcoPlaga, "Charco de plaga", 10f, "Nube de veneno en la mira, hasta 5 casillas.", null, plagueCloud),
            Mini(MiniSkill.Diablillos, "Diablillos", 16f, "Invoca 2 diablillos durante 6 s que persiguen al rival más cercano y muerden 1 cada segundo.", null, f9.Imp));
        Minis(priest,
            Mini(MiniSkill.LuzSanadora, "Luz sanadora", 7f, "Cura 3 al aliado herido más cercano a la mira, o a sí misma.", aegisFx),
            Mini(MiniSkill.Destello, "Destello", 14f, "Aturde 0,8 s a los rivales a 2,5 casillas.", spark));
        Minis(engineer,
            Mini(MiniSkill.Granada, "Granada", 8f, "Explota en la mira (hasta 6 casillas) a los 0,5 s: 3 de daño en 1,5 casillas.", blast),
            Mini(MiniSkill.Sobrecarga, "Sobrecarga", 15f, "Un 50% más de cadencia durante 4 s.", null));

        var samurai = MakeSamurai(spark, slash, waveBullet);
        var f10 = MakeF10Content(spark, slash, blast, aegisFx, drainFx);
        ApplyVfx();
        return new[] { paladin, rogue, huntress, witch, priest, engineer, samurai, f10[0], f10[1], f10[2], f10[3], f10[4] };
    }

    static MiniSkillData Mini(MiniSkill kind, string name, float cooldown, string description, GameObject effect, GameObject prefab = null) =>
        new() { kind = kind, name = name, cooldown = cooldown, description = description, effect = effect, prefab = prefab };

    static void Minis(ClassData c, MiniSkillData quick, MiniSkillData extra)
    {
        if (c == null) return;
        c.quick = quick;
        c.extra = extra;
        EditorUtility.SetDirty(c);
    }

    // ---------- Prefabs de red de F7 ----------

    static GameObject MakeZonePrefab(string name, Texture2D tex, float radius, float duration, int heal, int damage, int poison,
        string art = null)
    {
        int texWidth = tex.width;
        var sprite = SpriteFromTexture(name.ToLowerInvariant(), tex);
        // Con dibujo propio se usa ese sprite y su ancho.
        var artSprite = art != null ? Art(art, null) : null;
        if (artSprite != null) { sprite = artSprite; texWidth = (int)artSprite.rect.width; }
        var root = new GameObject(name);
        var sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder - 4;
        // El disco mide tex.width píxeles; se escala para que cubra el radio.
        float size = texWidth / (float)PixelArtImporter.PixelsPerUnit;
        root.transform.localScale = Vector3.one * (radius * 2f / size);
        root.AddComponent<NetworkObject>();
        var zone = root.AddComponent<SkillZone>();
        SetFloat(zone, "radius", radius);
        SetFloat(zone, "duration", duration);
        SetInt(zone, "healAllies", heal);
        SetInt(zone, "damageEnemies", damage);
        SetInt(zone, "poisonDamage", poison);
        Set(zone, "visual", sr);
        return SavePrefab(root, name);
    }

    static GameObject MakeTrapPrefab(Sprite sprite)
    {
        var root = new GameObject("Trap");
        var sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder - 3;
        root.AddComponent<NetworkObject>();
        Set(root.AddComponent<Trap>(), "visual", sr);
        return SavePrefab(root, "Trap");
    }

    static GameObject MakeEngineerTurretPrefab(Sprite sprite, Bullet shot)
    {
        var root = new GameObject("EngineerTurret");
        var box = root.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.6f, 0.6f);
        var head = new GameObject("Head");
        head.transform.SetParent(root.transform, false);
        var sr = head.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder - 1;
        AddLight(root, new Color(1f, 0.7f, 0.3f), 0.5f, 1.4f);
        root.AddComponent<NetworkObject>();
        var turret = root.AddComponent<EngineerTurret>();
        Set(turret, "bullet", shot);
        Set(turret, "head", head.transform);
        return SavePrefab(root, "EngineerTurret");
    }

    static void MakeCratePrefab(Sprite sprite, Sprite cracked) => MakeCratePrefab("Crate", sprite, cracked, false, null);

    /// Caja normal o barril explosivo (rojizo, 2 golpes, estalla con 4 de daño en 1,8 casillas).
    static void MakeCratePrefab(string name, Sprite sprite, Sprite cracked, bool explosive, GameObject blast)
    {
        var root = new GameObject(name);
        var box = root.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.85f, 0.85f);
        var sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder - 2;
        root.AddComponent<NetworkObject>();
        var crate = root.AddComponent<Crate>();
        Set(crate, "sprite", sr);
        Set(crate, "crackedSprite", cracked);
        if (explosive)
        {
            SetInt(crate, "hits", 2);
            SetBool(crate, "explosive", true);
            SetColor(crate, "tint", new Color(1f, 0.5f, 0.4f));
            Set(crate, "blastEffect", blast);
            AddLight(root, new Color(1f, 0.45f, 0.2f), 0.6f, 1.2f);
        }
        SavePrefab(root, name);
    }

    static void MakeChestPrefab(string name, Sprite closed, Sprite open, bool central)
    {
        var root = new GameObject(name);
        var box = root.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.9f, 0.6f);
        var sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = closed;
        sr.sortingOrder = HeroOrder - 2;
        AddLight(root, central ? new Color(1f, 0.7f, 0.3f) : new Color(1f, 0.85f, 0.5f), central ? 1f : 0.5f, central ? 2.5f : 1.4f);
        root.AddComponent<NetworkObject>();
        var chest = root.AddComponent<Chest>();
        SetBool(chest, "central", central);
        SetFloat(chest, "openRadius", 1.15f);
        Set(chest, "sprite", sr);
        Set(chest, "closedSprite", closed);
        Set(chest, "openSprite", open);
        SavePrefab(root, name);
    }

    static void MakePickupPrefab(string name, Sprite sprite, PickupKind kind, Color glow)
    {
        var root = new GameObject(name);
        var col = root.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.35f;
        var visual = new GameObject("Sprite");
        visual.transform.SetParent(root.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder - 3;
        var pickup = root.AddComponent<Pickup>();
        Set(pickup, "sprite", sr);
        var so = new SerializedObject(pickup);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.ApplyModifiedPropertiesWithoutUndo();
        AddLight(root, glow, 0.5f, 1f);
        root.AddComponent<NetworkObject>();
        ConfigureTransform(root.AddComponent<NetworkTransform>(), NetworkTransform.AuthorityModes.Server);
        SavePrefab(root, name);
    }

    static readonly string[] F7NetworkPrefabs =
    {
        "Crate", "Barrel", "Chest", "CentralChest", "Shard", "HealthOrb", "EnergyOrb", "ZonaConsagracion", "NubeVeneno", "LluviaFlechas", "Trap", "EngineerTurret", "Imp", "Esqueleto", "TotemCuracion", "TotemRayos",
    };

    // ---------- Cajas y cofres de cada mapa ----------

    static T LoadPrefab<T>(string name) where T : Component => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab").GetComponent<T>();

    /// Coloca los puntos de cajas, cofres y cofre central. Los puntos que caen en un muro se mueven a la casilla libre más cercana.
    static void AddProps(MapParts m, IEnumerable<Vector2> crates, IEnumerable<Vector2> chests, Vector2? central)
    {
        var root = new GameObject("Props");
        root.transform.SetParent(m.Root.transform, false);
        Transform Point(string n, Vector2 p)
        {
            var go = new GameObject(n);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = FreeCell(m, p);
            return go.transform;
        }
        var crateList = new List<Object>();
        foreach (var c in crates) crateList.Add(Point($"Crate{crateList.Count + 1}", c));
        var chestList = new List<Object>();
        foreach (var c in chests) chestList.Add(Point($"Chest{chestList.Count + 1}", c));
        var spawner = root.AddComponent<PropSpawner>();
        Set(spawner, "cratePrefab", LoadPrefab<Crate>("Crate"));
        Set(spawner, "barrelPrefab", LoadPrefab<Crate>("Barrel"));
        Set(spawner, "chestPrefab", LoadPrefab<Chest>("Chest"));
        Set(spawner, "centralChestPrefab", LoadPrefab<Chest>("CentralChest"));
        Set(spawner, "shardPrefab", LoadPrefab<Pickup>("Shard"));
        Set(spawner, "healthOrbPrefab", LoadPrefab<Pickup>("HealthOrb"));
        Set(spawner, "energyOrbPrefab", LoadPrefab<Pickup>("EnergyOrb"));
        SetArray(spawner, "cratePoints", crateList.ToArray());
        SetArray(spawner, "chestPoints", chestList.ToArray());
        if (central.HasValue) Set(spawner, "centralPoint", Point("CentralChest", central.Value));
        Set(m.Map, "props", spawner);
        Debug.Log($"[PrototypeSetup] {m.Root.name}: cajas={crateList.Count} cofres={chestList.Count} central={central.HasValue}");
    }

    /// Centro de la casilla libre (sin muro) más cercana a p, en coordenadas locales del mapa.
    static Vector2 FreeCell(MapParts m, Vector2 p)
    {
        var start = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), 0);
        for (int r = 0; r < 6; r++)
        for (int dx = -r; dx <= r; dx++)
        for (int dy = -r; dy <= r; dy++)
        {
            var c = start + new Vector3Int(dx, dy, 0);
            if (!m.Walls.HasTile(c) && m.Floor.HasTile(c)) return new Vector2(c.x + 0.5f, c.y + 0.5f);
        }
        return p;
    }

    static void MarkOrder(MapDefinition map, int order)
    {
        var so = new SerializedObject(map);
        so.FindProperty("order").intValue = order;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------- Coliseo en ruinas (ERS 5.4) ----------

    /// 90x90 casillas: arena central redonda con 4 entradas y el cofre del centro, y 4 sectores
    /// (bosque, mina, pantano y nieve) con su color de suelo y su cobertura. 10 puntos de aparición,
    /// 12 de runas, 6 cofres y 30 cajas. Todos contra todos.
    static void BuildColiseum(Tile wall)
    {
        var m = MakeMap("Coliseo en ruinas", new Vector2(400f, 0f), false, false);
        MarkOrder(m.Map, 0);
        const int half = 45;
        var sectors = new[]
        {
            MakeFloorTile("floor_forest", 61, new Color32(48, 74, 56, 255)),
            MakeFloorTile("floor_mine", 67, new Color32(78, 62, 50, 255)),
            MakeFloorTile("floor_swamp", 71, new Color32(44, 66, 70, 255)),
            MakeFloorTile("floor_snow", 73, new Color32(112, 120, 140, 255)),
        };
        var arena = MakeFloorTile("floor_sand", 79, new Color32(120, 104, 80, 255));
        for (int x = -half; x < half; x++)
        for (int y = -half; y < half; y++)
        {
            var cell = new Vector3Int(x, y, 0);
            if (x == -half || y == -half || x == half - 1 || y == half - 1) { m.Walls.SetTile(cell, wall); continue; }
            float d = Mathf.Sqrt((x + 0.5f) * (x + 0.5f) + (y + 0.5f) * (y + 0.5f));
            int sector = x < 0 ? (y >= 0 ? 0 : 2) : (y >= 0 ? 1 : 3);
            m.Floor.SetTile(cell, d < 11f ? arena : sectors[sector]);
        }
        // Variantes de suelo de cada sector y de la arena (nieve y arena con textura).
        VaryFloor(m, sectors[0], 62, ("floor_forest_2", 22), ("floor_forest_3", 5));
        VaryFloor(m, sectors[1], 63, ("floor_mine_3", 12));
        VaryFloor(m, sectors[2], 64, ("floor_swamp_2", 22), ("floor_swamp_3", 8));
        VaryFloor(m, sectors[3], 65, ("floor_snow_2", 35), ("floor_snow_3", 1));
        VaryFloor(m, arena, 66, ("floor_sand_2", 55));

        // Muro de la arena (radio 11 a 12) con 4 entradas de 5 casillas.
        for (int x = -13; x <= 13; x++)
        for (int y = -13; y <= 13; y++)
        {
            float d = Mathf.Sqrt((x + 0.5f) * (x + 0.5f) + (y + 0.5f) * (y + 0.5f));
            if (d < 11f || d > 12.2f) continue;
            if (Mathf.Abs(x) <= 2 || Mathf.Abs(y) <= 2) continue;
            PlaceWall(m.Walls, m.Floor, wall, x, y);
        }

        // Cobertura igual en los 4 sectores (girada), para que ninguna salida tenga ventaja.
        var cover = new[]
        {
            new Vector2Int(18, 18), new Vector2Int(30, 12), new Vector2Int(12, 30), new Vector2Int(34, 34),
            new Vector2Int(24, 36), new Vector2Int(36, 24), new Vector2Int(20, 6), new Vector2Int(6, 20),
        };
        // Cada sector usa su bloque: arbustos (bosque), roca (mina), muro con musgo (pantano) y hielo (nieve).
        Tile Block(int sx, int sy)
        {
            string n = sx > 0 ? (sy > 0 ? "block_mine" : "block_snow") : (sy > 0 ? "block_forest" : "block_swamp");
            return ArtTile("Tiles", n, Tile.ColliderType.Grid) ?? wall;
        }
        foreach (var c in cover)
            foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
                Pillar(m, Block(sx, sy), sx > 0 ? c.x : -c.x - 2, sy > 0 ? c.y : -c.y - 2);
        // Muros en L en cada sector.
        foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
        {
            var block = Block(sx, sy);
            for (int i = 0; i < 6; i++)
            {
                PlaceWall(m.Walls, m.Floor, block, sx * (26 + i), sy * 26);
                PlaceWall(m.Walls, m.Floor, block, sx * 26, sy * (26 + i));
            }
        }

        var spawns = new List<(Vector2, int)>();
        for (int i = 0; i < 10; i++)
        {
            float a = (i * 36f + 18f) * Mathf.Deg2Rad;
            spawns.Add((new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 33f, -1));
        }
        var runes = new List<Vector2>();
        foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
        {
            runes.Add(new Vector2(sx * 15.5f, sy * 22.5f));
            runes.Add(new Vector2(sx * 22.5f, sy * 15.5f));
            runes.Add(new Vector2(sx * 29.5f, sy * 29.5f));
        }
        // El FreeCell de los puntos de aparición y runas se aplica moviéndolos fuera de muros.
        var freeSpawns = spawns.ConvertAll(s => (FreeCell(m, s.Item1), s.Item2)).ToArray();
        var freeRunes = runes.ConvertAll(r => FreeCell(m, r)).ToArray();
        FinishMap(m, freeSpawns, freeRunes, new Vector2[0]);

        var crates = new List<Vector2>();
        var crateBase = new[]
        {
            new Vector2(14, 14), new Vector2(16, 26), new Vector2(26, 16), new Vector2(31, 31),
            new Vector2(38, 18), new Vector2(18, 38), new Vector2(40, 40),
        };
        foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
            foreach (var c in crateBase) crates.Add(new Vector2(sx * c.x, sy * c.y));
        crates.Add(new Vector2(-6, 6)); crates.Add(new Vector2(6, -6));
        var chests = new[]
        {
            new Vector2(-28, 0), new Vector2(28, 0), new Vector2(0, 28), new Vector2(0, -28), new Vector2(-21, 21), new Vector2(21, -21),
        };
        AddProps(m, crates, chests, new Vector2(0.5f, 0.5f));
        DecorColiseum(m, wall);
    }

    static Tile MakeFloorTile(string name, int seed, Color32 color)
    {
        MakeTile(name, Art($"Tiles/{name}", SpriteFromTexture(name, FloorTexture(seed, color))), Tile.ColliderType.None);
        return AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/{name}.asset");
    }

    /// Cajas y cofres de la sala de pruebas y de la Fortaleza.
    static void AddTestRoomProps(MapParts m)
    {
        MarkOrder(m.Map, 1);
        AddProps(m,
            new[] { new Vector2(-16, 2), new Vector2(16, 2), new Vector2(-8, 8), new Vector2(8, -8), new Vector2(-14, -4), new Vector2(14, -4), new Vector2(0, 6), new Vector2(0, -6) },
            new[] { new Vector2(-19, 0), new Vector2(19, 0) },
            new Vector2(0.5f, 0.5f));
    }

    static void AddFortressProps(MapParts m)
    {
        var crates = new List<Vector2>();
        var half = new[]
        {
            new Vector2(-36, 6), new Vector2(-36, -6), new Vector2(-24, 3), new Vector2(-24, -4), new Vector2(-8, 4),
            new Vector2(-8, -5), new Vector2(-36, 20), new Vector2(-24, 30), new Vector2(-14, 22), new Vector2(-4, 26),
            new Vector2(-36, -20), new Vector2(-24, -30), new Vector2(-14, -22), new Vector2(-4, -26), new Vector2(-30, 16),
        };
        foreach (var c in half) { crates.Add(c); crates.Add(new Vector2(-c.x - 1, c.y)); }
        var chests = new[] { new Vector2(-18, 28), new Vector2(17, 28), new Vector2(-18, -29), new Vector2(17, -29), new Vector2(-20, -3), new Vector2(19, 3) };
        AddProps(m, crates, chests, new Vector2(0.5f, 0.5f));
    }
}
