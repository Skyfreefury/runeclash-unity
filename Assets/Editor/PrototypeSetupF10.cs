using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

/// Las 5 clases nuevas (docs/CLASES.md, sección 11): Bárbara, Monje, Nigromante, Chamana y Druida,
/// con sus armas, proyectiles, esqueleto y tótems.
public static partial class PrototypeSetup
{
    static ClassData[] MakeF10Content(GameObject spark, GameObject slash, GameObject blast, GameObject aegisFx, GameObject drainFx)
    {
        var rayo = LoadPrefab<Bullet>("Rayo");
        var axeShot = MakeBullet("HachaGiratoria", Art("Fx/axe_spin", rayo.GetComponent<SpriteRenderer>().sprite), spark, new Color(0.8f, 0.8f, 0.8f));
        var chiShot = MakeBullet("PunoChi", Art("Fx/chi_fist", rayo.GetComponent<SpriteRenderer>().sprite), spark, new Color(0.9f, 0.95f, 1f));
        SetFloat(chiShot, "lifetime", 0.7f);
        var soulShot = MakeBullet("AlmaVerde", Art("Fx/soul_bolt", rayo.GetComponent<SpriteRenderer>().sprite), spark, new Color(0.4f, 1f, 0.5f));
        var thornShot = MakeBullet("Espina", Art("Fx/thorn", rayo.GetComponent<SpriteRenderer>().sprite), spark, new Color(0.5f, 0.9f, 0.4f));
        soulShot = Visible(soulShot, 1.35f, new Color(0.4f, 1f, 0.5f), 0.2f);
        thornShot = Visible(thornShot, 1.35f, new Color(0.5f, 0.9f, 0.4f));
        var skeleton = MakeSkeletonPrefab(spark);
        var healTotem = MakeTotemPrefab("TotemCuracion", "Fx/totem_heal", TotemKind.Curacion, 3f, 1f, 1, aegisFx, new Color(0.5f, 1f, 0.5f));
        // Rayo animado de effects.png para la Cadena de rayos y el tótem; sin él, la chispa.
        var boltFx = AnimateEffect(MakeEffect("RayoFx", spark.GetComponent<SpriteRenderer>().sprite, 0.2f, new Color(0.5f, 0.8f, 1f), 1.2f, 1.6f), "lightning", 0.3f, 1.2f);
        if (boltFx.GetComponent<TimedEffect>() == null || boltFx.GetComponent<SpriteRenderer>().sprite == spark.GetComponent<SpriteRenderer>().sprite) boltFx = spark;
        var boltTotem = MakeTotemPrefab("TotemRayos", "Fx/totem_bolt", TotemKind.Rayos, 5f, 0.6f, 1, boltFx, new Color(0.5f, 0.8f, 1f));

        // ---------- Bárbara ----------
        var b1 = MakeWeapon("hacha_lenador", w =>
        {
            w.displayName = "Hacha de leñador"; w.sprite = Art("Weapons/hacha_lenador", null);
            w.melee = true; w.damage = 3; w.attacksPerSecond = 2.2f; w.meleeRange = 1.6f; w.meleeArcDegrees = 140f;
            w.slashEffect = slash; w.shake = 0.08f;
        });
        var b2 = MakeWeapon("gran_hacha", w =>
        {
            w.displayName = "Gran hacha"; w.sprite = Art("Weapons/gran_hacha", null);
            w.melee = true; w.damage = 5; w.attacksPerSecond = 1.3f; w.meleeRange = 1.9f; w.meleeArcDegrees = 160f;
            w.slashEffect = slash; w.shake = 0.12f;
        });
        var b3 = MakeWeapon("hachas_arrojadizas", w =>
        {
            w.displayName = "Hachas arrojadizas"; w.sprite = Art("Weapons/hachas_arrojadizas", null);
            w.melee = false; w.damage = 3; w.attacksPerSecond = 1.8f; w.projectile = axeShot; w.projectileSpeed = 13f;
            w.pierceCount = 1; w.spreadDegrees = 3f; w.shake = 0.06f;
        });
        var b4 = MakeWeapon("rompecraneos", w =>
        {
            w.displayName = "Rompecráneos"; w.sprite = Art("Weapons/rompecraneos", null);
            w.melee = true; w.damage = 5; w.attacksPerSecond = 1.4f; w.meleeRange = 1.9f; w.meleeArcDegrees = 170f;
            w.slashEffect = slash; w.shake = 0.13f;
            w.special = WeaponSpecial.BajaRecargaHabilidad;
        });
        var barbarian = MakeClass("barbara", c =>
        {
            c.displayName = "Bárbara"; c.role = "Tanque"; ApplyClassArt(c, "barbarian", Recolor("barbarian", KnightRows, "HhBb", "DDRn"));
            c.maxHealth = 9; c.maxShield = 4; c.maxEnergy = 150; c.moveSpeed = 5.7f;
            c.rollDodge = true;
            c.weapons = Unlocks(b1, b2, b3, b4);
            c.skill = ClassSkill.Furia; c.skillName = "Furia"; c.skillCooldown = 12f; c.skillDuration = 5f;
            c.skillValue = 0f; c.skillPrefab = null; c.skillEffect = null;
            c.passive = "Rabia: con la mitad de vida o menos ataca un 30% más rápido.";
        });
        Minis(barbarian,
            Mini(MiniSkill.Torbellino, "Torbellino", 8f, "Gira con el arma: 2 de daño a los rivales a 2 casillas.", slash),
            Mini(MiniSkill.SaltoBrutal, "Salto brutal", 12f, "Salta a la mira (hasta 5 casillas): 2 de daño y ralentiza un 50% 2 s en 1,8 casillas.", blast));

        // ---------- Monje ----------
        var m1 = MakeWeapon("vendas", w =>
        {
            w.displayName = "Vendas"; w.sprite = Art("Weapons/vendas", null);
            w.melee = true; w.damage = 1; w.attacksPerSecond = 5f; w.meleeRange = 1.2f; w.meleeArcDegrees = 100f;
            w.slashEffect = slash; w.shake = 0.03f;
        });
        var m2 = MakeWeapon("punos_hierro", w =>
        {
            w.displayName = "Puños de hierro"; w.sprite = Art("Weapons/punos_hierro", null);
            w.melee = true; w.damage = 2; w.attacksPerSecond = 4f; w.meleeRange = 1.25f; w.meleeArcDegrees = 100f;
            w.slashEffect = slash; w.shake = 0.05f;
        });
        var m3 = MakeWeapon("garras_tigre", w =>
        {
            w.displayName = "Garras de tigre"; w.sprite = Art("Weapons/garras_tigre", null);
            w.melee = true; w.damage = 2; w.attacksPerSecond = 4.5f; w.meleeRange = 1.4f; w.meleeArcDegrees = 120f;
            w.poisonDamage = 2; w.poisonSeconds = 2f; w.slashEffect = slash; w.shake = 0.05f;
        });
        var m4 = MakeWeapon("punos_dragon", w =>
        {
            w.displayName = "Puños del dragón"; w.sprite = Art("Weapons/punos_dragon", null);
            w.melee = true; w.damage = 3; w.attacksPerSecond = 4.5f; w.meleeRange = 1.35f; w.meleeArcDegrees = 120f;
            w.slashEffect = slash; w.shake = 0.06f;
            w.special = WeaponSpecial.OndaDeLuz; w.specialProjectile = chiShot; w.specialDamage = 2; w.specialSpeed = 14f;
        });
        var monk = MakeClass("monje", c =>
        {
            c.displayName = "Monje"; c.role = "Daño cuerpo a cuerpo"; ApplyClassArt(c, "monk", Recolor("monk", KnightRows, "HhBb", "XxAa"));
            c.maxHealth = 6; c.maxShield = 3; c.maxEnergy = 150; c.moveSpeed = 6.2f;
            c.rollDodge = true;
            c.weapons = Unlocks(m1, m2, m3, m4);
            c.skill = ClassSkill.RafagaPunos; c.skillName = "Ráfaga de puños"; c.skillCooldown = 12f; c.skillDuration = 2.5f;
            c.skillValue = 0f; c.skillPrefab = null; c.skillEffect = null;
            c.passive = "Serenidad: la esquiva recarga en la mitad de tiempo.";
        });
        Minis(monk,
            Mini(MiniSkill.PalmaChi, "Palma de chi", 6f, "Lanza un puño de energía que atraviesa hasta 3 rivales: 3 de daño.", null, chiShot.gameObject),
            Mini(MiniSkill.PasoViento, "Paso del viento", 9f, "Salta 4 casillas hacia la mira y no recibe golpes durante 0,5 s.", null));

        // ---------- Nigromante ----------
        var n1 = MakeWeapon("varita_hueso", w =>
        {
            w.displayName = "Varita de hueso"; w.sprite = Art("Weapons/varita_hueso", null);
            w.damage = 2; w.attacksPerSecond = 2.6f; w.projectile = soulShot; w.projectileSpeed = 14f; w.shake = 0.03f;
        });
        var n2 = MakeWeapon("baston_calaveras", w =>
        {
            w.displayName = "Bastón de calaveras"; w.sprite = Art("Weapons/baston_calaveras", null);
            w.damage = 2; w.attacksPerSecond = 2.2f; w.projectile = soulShot; w.projectileSpeed = 12f; w.homingDegrees = 90f; w.shake = 0.05f;
        });
        var n3 = MakeWeapon("libro_almas", w =>
        {
            w.displayName = "Libro de almas"; w.sprite = Art("Weapons/libro_almas", null);
            w.damage = 1; w.attacksPerSecond = 2.6f; w.projectile = soulShot; w.projectileSpeed = 12f;
            w.projectileCount = 3; w.spreadDegrees = 14f; w.shake = 0.05f;
        });
        var n4 = MakeWeapon("guadana_vacio", w =>
        {
            w.displayName = "Guadaña del vacío"; w.sprite = Art("Weapons/guadana_vacio", null);
            w.damage = 3; w.attacksPerSecond = 2.5f; w.projectile = soulShot; w.projectileSpeed = 14f; w.pierceCount = 2; w.shake = 0.07f;
        });
        var necro = MakeClass("nigromante", c =>
        {
            c.displayName = "Nigromante"; c.role = "Control"; ApplyClassArt(c, "necromancer", Recolor("necromancer", MageRows, "PpY", "DDZ"));
            c.maxHealth = 6; c.maxShield = 4; c.maxEnergy = 180; c.moveSpeed = 5.4f;
            c.rollDodge = false;
            c.weapons = Unlocks(n1, n2, n3, n4);
            c.skill = ClassSkill.AlzarMuertos; c.skillName = "Alzar muertos"; c.skillCooldown = 18f; c.skillDuration = 8f;
            c.skillValue = 0f; c.skillPrefab = skeleton; c.skillEffect = null;
            c.passive = "Cosecha: cada baja levanta un esqueleto durante 5 s donde cayó el rival.";
        });
        Minis(necro,
            Mini(MiniSkill.InvocarEsqueleto, "Esqueleto", 10f, "Levanta un esqueleto durante 6 s que persigue al rival más cercano y muerde 2 cada segundo.", null, skeleton),
            Mini(MiniSkill.ExplosionCadaver, "Explosión de cadáver", 8f, "Hace estallar sus esqueletos: 3 de daño en 1,6 casillas alrededor de cada uno.", blast));

        // ---------- Chamana ----------
        var s1 = MakeWeapon("baston_plumas", w =>
        {
            w.displayName = "Bastón de plumas"; w.sprite = Art("Weapons/baston_plumas", null);
            w.damage = 2; w.attacksPerSecond = 2.4f; w.projectile = rayo; w.projectileSpeed = 16f; w.shake = 0.03f;
        });
        var s2 = MakeWeapon("tambor_ritual", w =>
        {
            w.displayName = "Tambor ritual"; w.sprite = Art("Weapons/tambor_ritual", null);
            w.damage = 2; w.attacksPerSecond = 2f; w.projectile = rayo; w.projectileSpeed = 14f;
            w.chainCount = 1; w.chainRange = 3.5f; w.shake = 0.05f;
        });
        var s3 = MakeWeapon("lanza_trueno", w =>
        {
            w.displayName = "Lanza del trueno"; w.sprite = Art("Weapons/lanza_trueno", null);
            w.damage = 3; w.attacksPerSecond = 1.5f; w.projectile = rayo; w.projectileSpeed = 18f; w.pierceCount = 2; w.shake = 0.07f;
        });
        var s4 = MakeWeapon("cetro_espiritus", w =>
        {
            w.displayName = "Cetro de los espíritus"; w.sprite = Art("Weapons/cetro_espiritus", null);
            w.damage = 2; w.attacksPerSecond = 3f; w.projectile = rayo; w.projectileSpeed = 16f;
            w.chainCount = 2; w.chainRange = 4f; w.shake = 0.05f;
        });
        var shaman = MakeClass("chamana", c =>
        {
            c.displayName = "Chamana"; c.role = "Apoyo"; ApplyClassArt(c, "shaman", Recolor("shaman", MageRows, "PpY", "LlX"));
            c.maxHealth = 6; c.maxShield = 4; c.maxEnergy = 200; c.moveSpeed = 5.5f;
            c.rollDodge = false;
            c.weapons = Unlocks(s1, s2, s3, s4);
            c.skill = ClassSkill.TotemCuracion; c.skillName = "Tótem de curación"; c.skillCooldown = 16f; c.skillDuration = 8f;
            c.skillValue = 0f; c.skillPrefab = healTotem; c.skillEffect = null;
            c.passive = "Ecos: cada rayo de su tótem la cura 1.";
        });
        Minis(shaman,
            Mini(MiniSkill.TotemRayos, "Tótem de rayos", 12f, "Tótem durante 6 s que lanza un rayo de 1 al rival más cercano (5 casillas) cada 0,6 s.", null, boltTotem),
            Mini(MiniSkill.CadenaRayos, "Cadena de rayos", 9f, "Rayo al rival más cercano a la mira (hasta 7): 3 de daño y salta a 2 rivales más con 2.", boltFx));

        // ---------- Druida ----------
        var d1 = MakeWeapon("baston_roble", w =>
        {
            w.displayName = "Bastón de roble"; w.sprite = Art("Weapons/baston_roble", null);
            w.damage = 2; w.attacksPerSecond = 2.4f; w.projectile = thornShot; w.projectileSpeed = 14f; w.shake = 0.03f;
        });
        var d2 = MakeWeapon("hoz_luna", w =>
        {
            w.displayName = "Hoz de luna"; w.sprite = Art("Weapons/hoz_luna", null);
            w.melee = true; w.damage = 2; w.attacksPerSecond = 3f; w.meleeRange = 1.4f; w.meleeArcDegrees = 140f;
            w.slashEffect = slash; w.shake = 0.05f;
        });
        var d3 = MakeWeapon("semillas_espino", w =>
        {
            w.displayName = "Semillas de espino"; w.sprite = Art("Weapons/semillas_espino", null);
            w.damage = 1; w.attacksPerSecond = 1.8f; w.projectile = thornShot; w.projectileSpeed = 12f;
            w.projectileCount = 3; w.spreadDegrees = 18f; w.shake = 0.05f;
        });
        var d4 = MakeWeapon("baston_bosque", w =>
        {
            w.displayName = "Báculo del bosque antiguo"; w.sprite = Art("Weapons/baston_bosque", null);
            w.damage = 2; w.attacksPerSecond = 3f; w.projectile = thornShot; w.projectileSpeed = 14f; w.pierceCount = 1;
            w.healAllies = 1; w.shake = 0.05f;
        });
        var druid = MakeClass("druida", c =>
        {
            c.displayName = "Druida"; c.role = "Apoyo y tanque"; ApplyClassArt(c, "druid", Recolor("druid", MageRows, "PpY", "ZzX"));
            c.maxHealth = 9; c.maxShield = 4; c.maxEnergy = 180; c.moveSpeed = 5.6f;
            c.rollDodge = true;
            c.weapons = Unlocks(d1, d2, d3, d4);
            c.skill = ClassSkill.FormaOso; c.skillName = "Forma de oso"; c.skillCooldown = 14f; c.skillDuration = 10f;
            c.skillValue = 4f; c.skillPrefab = null; c.skillEffect = slash;
            c.passive = "Savia: recupera 1 de vida cada 6 s.";
        });
        Minis(druid,
            Mini(MiniSkill.Rejuvenecer, "Rejuvenecer", 12f, "Él y los aliados a 3,5 casillas curan 1 y luego 1 por segundo durante 3 s.", aegisFx),
            Mini(MiniSkill.Raices, "Raíces", 12f, "Los rivales en 2 casillas alrededor de la mira (hasta 6) reciben 1 y quedan inmovilizados 1,5 s.", drainFx));

        return new[] { barbarian, monk, necro, shaman, druid };
    }

    /// Esqueleto del Nigromante: el mismo comportamiento que el diablillo, más lento y con más alcance.
    static GameObject MakeSkeletonPrefab(GameObject hitEffect)
    {
        var root = new GameObject("Esqueleto");
        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = Art("Fx/skeleton", SpriteFromRows("skeleton_fallback", ImpRows));
        sr.sortingOrder = HeroOrder;
        AddLight(root, new Color(0.4f, 1f, 0.5f), 0.4f, 1f);
        root.AddComponent<NetworkObject>();
        ConfigureTransform(root.AddComponent<NetworkTransform>(), NetworkTransform.AuthorityModes.Server);
        var imp = root.AddComponent<Imp>();
        Set(imp, "visual", sr);
        Set(imp, "biteEffect", hitEffect);
        SetFloat(imp, "speed", 4.5f);
        SetFloat(imp, "sightRange", 9f);
        SetFloat(imp, "biteRange", 0.85f);
        SetFloat(imp, "biteInterval", 1f);
        SetInt(imp, "damage", 2);
        return SavePrefab(root, "Esqueleto");
    }

    static GameObject MakeTotemPrefab(string name, string art, TotemKind kind, float radius, float interval, int amount, GameObject pulse, Color glow)
    {
        var root = new GameObject(name);
        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = Art(art, SpriteFromRows(name + "_fallback", ImpRows));
        sr.sortingOrder = HeroOrder - 1;
        AddLight(root, glow, 0.6f, radius * 0.6f);
        root.AddComponent<NetworkObject>();
        ConfigureTransform(root.AddComponent<NetworkTransform>(), NetworkTransform.AuthorityModes.Server);
        var totem = root.AddComponent<Totem>();
        var so = new SerializedObject(totem);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetFloat(totem, "radius", radius);
        SetFloat(totem, "interval", interval);
        SetInt(totem, "amount", amount);
        Set(totem, "pulseEffect", pulse);
        return SavePrefab(root, name);
    }
}
