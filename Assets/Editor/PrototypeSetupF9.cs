using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

/// Próximos pasos de docs/CLASES.md, sección 10: proyectiles y objetos nuevos de las habilidades
/// (Disparo letal, Bola de fuego, Congelación, Martillo sagrado, diablillos) y la clase Samurái.
public static partial class PrototypeSetup
{
    static readonly string[] ImpRows =
    {
        "..O....O..",
        ".ORO..ORO.",
        ".ORRRRRRO.",
        "ORRERRERRO",
        "ORRRRRRRRO",
        ".ORRnnRRO.",
        "..ORRRRO..",
        ".ORO..ORO.",
        ".OO....OO.",
    };

    /// Lo que crean las habilidades nuevas de las clases actuales.
    struct F9Parts
    {
        public Bullet LethalArrow, Fireball;
        public GameObject FreezeFx, HolyFx, Imp;
    }

    static F9Parts MakeF9Parts(GameObject spark, GameObject blast)
    {
        var parts = new F9Parts();
        parts.LethalArrow = MakeBullet("FlechaLetal", Recolor("lethal_arrow", ArrowRows, "W", "R"), spark, new Color(1f, 0.3f, 0.25f));
        SetFloat(parts.LethalArrow, "lifetime", 1.2f);

        var meteor = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Meteoro.prefab");
        var meteorSprite = meteor != null ? meteor.GetComponent<SpriteRenderer>().sprite : null;
        parts.Fireball = MakeBullet("BolaFuego", Art("Fx/fireball", meteorSprite), spark, new Color(1f, 0.5f, 0.2f));
        SetFloat(parts.Fireball, "lifetime", 1.1f);
        SetFloat(parts.Fireball, "explosionRadius", 1.5f);
        SetInt(parts.Fireball, "explosionDamage", 3);
        SetInt(parts.Fireball, "explosionPoison", 2);
        Set(parts.Fireball, "explosionEffect", blast);

        parts.FreezeFx = MakeEffect("CongelacionFx", SpriteFromTexture("freeze_ring", RingTexture(80, 22f, 39f, Palette['C'])),
            0.5f, new Color(0.5f, 0.85f, 1f), 1.3f, 3f);
        parts.HolyFx = MakeEffect("MartilloSagradoFx", SpriteFromTexture("holy_ring", RingTexture(96, 30f, 47f, Palette['Y'])),
            0.35f, new Color(1f, 0.9f, 0.5f), 1.8f, 4f);
        parts.Imp = MakeImpPrefab(Art("Fx/imp", SpriteFromRows("imp", ImpRows)), spark);
        return parts;
    }

    static GameObject MakeImpPrefab(Sprite sprite, GameObject biteEffect)
    {
        var root = new GameObject("Imp");
        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = HeroOrder;
        AddLight(root, new Color(1f, 0.35f, 0.2f), 0.5f, 1.2f);
        root.AddComponent<NetworkObject>();
        var nt = root.AddComponent<NetworkTransform>();
        ConfigureTransform(nt, NetworkTransform.AuthorityModes.Server);
        var imp = root.AddComponent<Imp>();
        Set(imp, "visual", sr);
        Set(imp, "biteEffect", biteEffect);
        return SavePrefab(root, "Imp");
    }

    /// Samurái (docs/CLASES.md, sección 10.3): Katana, Nodachi, Katanas gemelas y Filo del Crepúsculo.
    static ClassData MakeSamurai(GameObject spark, GameObject slash, Bullet waveBullet)
    {
        var body = Recolor("samurai", KnightRows, "HhBb", "DDRn");
        var katanaS = Recolor("katana", SwordRows, "GT", "WD");
        var nodachiS = Recolor("nodachi", GreatswordRows, "GgT", "WhD");
        var twinS = Recolor("katanas_gemelas", CurvedRows, "G", "W");
        var duskS = Recolor("filo_crepusculo", GreatswordRows, "Gg", "RD");

        var cut = MakeBullet("CorteViento", waveBullet.GetComponent<SpriteRenderer>().sprite, spark, new Color(1f, 0.35f, 0.3f));
        SetBool(cut, "pierce", true);
        SetFloat(cut, "lifetime", 0.3f);
        cut.GetComponent<SpriteRenderer>().color = new Color(1f, 0.45f, 0.4f);
        EditorUtility.SetDirty(cut.gameObject);

        var k1 = MakeWeapon("katana", w =>
        {
            w.displayName = "Katana"; w.sprite = Art("Weapons/katana", katanaS); w.holdDistance = 0.45f;
            w.melee = true; w.damage = 2; w.attacksPerSecond = 3.5f; w.meleeRange = 1.45f; w.meleeArcDegrees = 130f;
            w.slashEffect = slash; w.shake = 0.05f;
        });
        var k2 = MakeWeapon("nodachi", w =>
        {
            w.displayName = "Nodachi"; w.sprite = Art("Weapons/nodachi", nodachiS); w.holdDistance = 0.55f;
            w.melee = true; w.damage = 4; w.attacksPerSecond = 1.6f; w.meleeRange = 1.8f; w.meleeArcDegrees = 130f;
            w.slashEffect = slash; w.shake = 0.09f;
        });
        var k3 = MakeWeapon("katanas_gemelas", w =>
        {
            w.displayName = "Katanas gemelas"; w.sprite = Art("Weapons/katana_corta", Art("Weapons/katanas_gemelas", twinS));
            w.offhandSprite = Art("Weapons/katana_corta", null); w.holdDistance = 0.4f;
            w.melee = true; w.damage = 2; w.attacksPerSecond = 4.5f; w.meleeRange = 1.4f; w.meleeArcDegrees = 140f;
            w.slashEffect = slash; w.shake = 0.04f;
        });
        var k4 = MakeWeapon("filo_crepusculo", w =>
        {
            w.displayName = "Filo del Crepúsculo"; w.sprite = Art("Weapons/filo_crepusculo", duskS); w.holdDistance = 0.55f;
            w.melee = true; w.damage = 3; w.attacksPerSecond = 3f; w.meleeRange = 1.6f; w.meleeArcDegrees = 140f;
            w.slashEffect = slash; w.shake = 0.07f;
            w.special = WeaponSpecial.OndaDeLuz; w.specialProjectile = cut; w.specialDamage = 2; w.specialSpeed = 14f;
        });
        var samurai = MakeClass("samurai", c =>
        {
            c.displayName = "Samurái"; c.role = "Daño cuerpo a cuerpo"; ApplyClassArt(c, "samurai", body);
            c.maxHealth = 7; c.maxShield = 4; c.maxEnergy = 150; c.moveSpeed = 5.8f;
            c.rollDodge = true;
            c.weapons = Unlocks(k1, k2, k3, k4);
            c.skill = ClassSkill.TormentaAcero; c.skillName = "Tormenta de acero"; c.skillCooldown = 14f;
            c.skillDuration = 1.2f; c.skillValue = 2.2f; c.skillEffect = slash; c.skillPrefab = null;
            c.passive = "Bushido: cada baja le devuelve el Iaido.";
        });
        Minis(samurai,
            Mini(MiniSkill.Iaido, "Iaido", 8f, "Se prepara 0,3 s y sale disparado 4 casillas en línea; hace 4 a todos los que cruza.", slash),
            Mini(MiniSkill.Parada, "Parada", 10f, "Postura de 0,5 s: no recibe daño y contraataca con 3 al primero que le golpee.", spark));
        return samurai;
    }
}
