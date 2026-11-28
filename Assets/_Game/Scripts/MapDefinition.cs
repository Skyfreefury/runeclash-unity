using System.Collections.Generic;
using UnityEngine;

/// Un mapa de la escena (ERS 5.4). Todos los mapas están en la misma escena, separados en el espacio;
/// el modo de la partida decide cuál se activa en todos los ordenadores.
/// En los modos pequeños (2v2 y 3v3) se cierran las rejas de los carriles norte y sur.
public class MapDefinition : MonoBehaviour
{
    public static readonly List<MapDefinition> All = new();
    public static MapDefinition Active { get; private set; }

    [SerializeField] string mapName = "Mapa";
    [SerializeField] bool forTeams;
    [SerializeField] GridNav nav;
    [SerializeField] RuneSpawner runes;
    [SerializeField] GameObject gates;

    public string MapName => mapName;
    public bool ForTeams => forTeams;
    public GridNav Nav => nav;
    public bool LanesClosed => gates != null && gates.activeSelf;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    /// Activa el mapa que toca para el modo. Las rejas solo se cierran en 2v2 y 3v3.
    public static void ActivateFor(MatchMode mode)
    {
        bool teams = mode != MatchMode.TodosContraTodos;
        MapDefinition chosen = null;
        foreach (var m in All) if (m.forTeams == teams) chosen = m;
        if (chosen == null) return;
        bool closeLanes = mode == MatchMode.Equipos2v2 || mode == MatchMode.Equipos3v3;
        if (chosen.gates != null) chosen.gates.SetActive(closeLanes);
        chosen.nav.Rebuild();
        GridNav.Instance = chosen.nav;
        RuneSpawner.Instance = chosen.runes;
        Active = chosen;
        var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (cam != null) cam.JumpTo(chosen.transform.position);
    }

    public bool Contains(Transform t) => t.IsChildOf(transform);
}
