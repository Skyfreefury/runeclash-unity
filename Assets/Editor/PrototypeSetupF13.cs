using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// Efectos animados de los prompts 40 y 41 (vfx_attack.png y vfx_support.png): un efecto propio por poder.
/// Si faltan los fotogramas de un efecto, el poder conserva el que tenía.
public static partial class PrototypeSetup
{
    static readonly Dictionary<MiniSkill, string> MiniVfx = new()
    {
        { MiniSkill.Carga, "dash" }, { MiniSkill.GritoDeGuerra, "warcry" },
        { MiniSkill.Congelacion, "frost" },
        { MiniSkill.Juicio, "holy" }, { MiniSkill.Bendicion, "heal" },
        { MiniSkill.PasoSombrio, "shadow" }, { MiniSkill.HojaEnvenenada, "poison" },
        { MiniSkill.LuzSanadora, "heal" }, { MiniSkill.Destello, "stun" },
        { MiniSkill.Sobrecarga, "rage" },
        { MiniSkill.Iaido, "dash" }, { MiniSkill.Parada, "shield" },
        { MiniSkill.Torbellino, "whirlwind" }, { MiniSkill.SaltoBrutal, "slam" },
        { MiniSkill.PalmaChi, "chi" }, { MiniSkill.PasoViento, "dash" },
        { MiniSkill.InvocarEsqueleto, "shadow" }, { MiniSkill.ExplosionCadaver, "poison" },
        { MiniSkill.CadenaRayos, "chain" },
        { MiniSkill.Rejuvenecer, "heal" }, { MiniSkill.Raices, "roots" },
        { MiniSkill.CharcoPlaga, "poison" }, { MiniSkill.Maldicion, "shadow" },
    };

    static readonly Dictionary<ClassSkill, string> MainVfx = new()
    {
        { ClassSkill.MartilloSagrado, "holy" }, { ClassSkill.Sombra, "shadow" },
        { ClassSkill.Egida, "shield" }, { ClassSkill.Furia, "rage" },
        { ClassSkill.RafagaPunos, "chi" }, { ClassSkill.TormentaAcero, "whirlwind" },
        { ClassSkill.FormaOso, "slash" },
    };

    /// Prefab VFX_<nombre> con sus fotogramas, o null si no hay dibujo.
    static GameObject VfxPrefab(string name, Dictionary<string, GameObject> cache)
    {
        if (cache.TryGetValue(name, out var done)) return done;
        var first = AssetDatabase.LoadAssetAtPath<Sprite>($"{NewArtDir}/Fx/Anim/vfx_{name}_0.png");
        GameObject prefab = null;
        if (first != null)
        {
            // Los de área se ven de 2 a 3 casillas; el aura y las estrellas, del tamaño del héroe.
            float scale = name switch { "stun" => 1f, "shield" or "rage" or "chi" => 1.1f, "slash" or "dash" or "chain" => 1.3f, _ => 1.6f };
            var color = name switch
            {
                "heal" or "poison" or "roots" => new Color(0.5f, 1f, 0.5f),
                "holy" or "warcry" or "stun" or "shield" => new Color(1f, 0.9f, 0.5f),
                "rage" => new Color(1f, 0.5f, 0.3f),
                "shadow" => new Color(0.6f, 0.4f, 1f),
                _ => new Color(0.6f, 0.85f, 1f),
            };
            prefab = AnimateEffect(MakeEffect($"VFX_{name}", first, 0.5f, color, 0.9f, 2f), $"vfx_{name}", 0.55f, scale);
        }
        cache[name] = prefab;
        return prefab;
    }

    static void ApplyVfx()
    {
        var cache = new Dictionary<string, GameObject>();
        int minis = 0, mains = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:ClassData", new[] { ClassDir }))
        {
            var c = AssetDatabase.LoadAssetAtPath<ClassData>(AssetDatabase.GUIDToAssetPath(guid));
            foreach (var m in new[] { c.quick, c.extra })
                if (m != null && MiniVfx.TryGetValue(m.kind, out var n) && VfxPrefab(n, cache) is GameObject fx) { m.effect = fx; minis++; }
            if (MainVfx.TryGetValue(c.skill, out var mn) && VfxPrefab(mn, cache) is GameObject mfx) { c.skillEffect = mfx; mains++; }
            EditorUtility.SetDirty(c);
        }
        // Tótems: pulso de curación y rayo.
        foreach (var (totem, n) in new[] { ("TotemCuracion", "heal"), ("TotemRayos", "chain") })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{totem}.prefab");
            if (prefab != null && prefab.TryGetComponent(out Totem t) && VfxPrefab(n, cache) is GameObject fx) Set(t, "pulseEffect", fx);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[PrototypeSetup] Efectos: {minis} habilidades cortas y {mains} principales con efecto propio.");
    }
}
