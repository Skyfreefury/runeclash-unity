using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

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
    [SerializeField] PropSpawner props;
    [SerializeField] GameObject gates;
    [Tooltip("Orden en la lista de mapas del modo: el 0 es el de por defecto.")]
    [SerializeField] int order;

    public string MapName => mapName;
    public bool ForTeams => forTeams;
    public GridNav Nav => nav;
    public bool LanesClosed => gates != null && gates.activeSelf;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    /// Mapas que admite el modo (ERS RF-30), en orden. El anfitrión elige uno (RF-05).
    public static List<MapDefinition> ForMode(MatchMode mode)
    {
        bool teams = mode != MatchMode.TodosContraTodos;
        var list = All.FindAll(m => m.forTeams == teams);
        list.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.mapName, b.mapName));
        return list;
    }

    /// Activa el mapa elegido para el modo. Las rejas solo se cierran en 2v2 y 3v3.
    public static void ActivateFor(MatchMode mode, int mapIndex = 0)
    {
        var list = ForMode(mode);
        if (list.Count == 0) return;
        var chosen = list[Mathf.Clamp(mapIndex, 0, list.Count - 1)];
        bool closeLanes = mode == MatchMode.Equipos2v2 || mode == MatchMode.Equipos3v3;
        if (chosen.gates != null) chosen.gates.SetActive(closeLanes);
        chosen.nav.Rebuild();
        GridNav.Instance = chosen.nav;
        RuneSpawner.Instance = chosen.runes;
        if (PropSpawner.Instance != null && PropSpawner.Instance != chosen.props) PropSpawner.Instance.Clear();
        PropSpawner.Instance = chosen.props;
        Active = chosen;
        var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (cam != null) cam.JumpTo(chosen.transform.position);
    }

    public bool Contains(Transform t) => t.IsChildOf(transform);

    Texture2D minimap;
    BoundsInt cellBounds;

    /// Casillas que ocupa el mapa, en coordenadas locales.
    public BoundsInt CellBounds { get { BuildMinimap(); return cellBounds; } }

    /// Textura de 1 píxel por casilla: muros claros, suelo oscuro y fuera del mapa transparente.
    public Texture2D Minimap { get { BuildMinimap(); return minimap; } }

    void BuildMinimap()
    {
        if (minimap != null) return;
        Tilemap walls = null, floor = null;
        foreach (var t in GetComponentsInChildren<Tilemap>(true))
        {
            if (t.name == "Walls") walls = t;
            else if (t.name == "Floor") floor = t;
        }
        if (walls == null) return;
        walls.CompressBounds();
        cellBounds = walls.cellBounds;
        minimap = new Texture2D(cellBounds.size.x, cellBounds.size.y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var wallColor = new Color(0.75f, 0.72f, 0.85f, 1f);
        var floorColor = new Color(0.2f, 0.18f, 0.27f, 0.9f);
        for (int x = 0; x < cellBounds.size.x; x++)
        for (int y = 0; y < cellBounds.size.y; y++)
        {
            var cell = new Vector3Int(cellBounds.xMin + x, cellBounds.yMin + y, 0);
            Color c = walls.HasTile(cell) ? wallColor : floor != null && floor.HasTile(cell) ? floorColor : Color.clear;
            minimap.SetPixel(x, y, c);
        }
        minimap.Apply();
    }
}
