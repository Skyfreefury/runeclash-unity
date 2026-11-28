using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

/// Ambientación de los mapas: variantes de suelo, muros con remate, bloques de cobertura de cada sector
/// del Coliseo y objetos de decoración (antorchas, estandartes, barriles, columnas, cristales...).
/// Los objetos que estorban son casillas del mapa de muros: bloquean balas, héroes y la navegación de los bots.
public static partial class PrototypeSetup
{
    const int GroundDecorOrder = -5;
    const int WallDecorOrder = 2;

    /// Casilla con un sprite de Art/<carpeta>. Sin dibujo devuelve null.
    static Tile ArtTile(string folder, string name, Tile.ColliderType collider)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{NewArtDir}/{folder}/{name}.png");
        if (sprite == null) return null;
        string tileName = folder == "Tiles" ? name : $"decor_{name}";
        // Se actualiza en su sitio: borrar y crear de nuevo dejaría sin dibujo los mapas que ya la usan.
        string path = $"{TileDir}/{tileName}.asset";
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            MakeTile(tileName, sprite, collider);
            return AssetDatabase.LoadAssetAtPath<Tile>(path);
        }
        tile.sprite = sprite;
        tile.colliderType = collider;
        EditorUtility.SetDirty(tile);
        return tile;
    }

    /// Muros en vista 3/4: con otro muro debajo se ve el remate (wall_top); si no, la cara de ladrillo,
    /// a veces agrietada o rota. Solo se cambian las casillas del muro genérico.
    static void DressWalls(MapParts m, Tile wall, int seed)
    {
        var top = ArtTile("Tiles", "wall_top", Tile.ColliderType.Grid);
        var faces = new List<Tile>();
        foreach (var n in new[] { "wall_2", "wall_3", "wall_4" })
        {
            var t = ArtTile("Tiles", n, Tile.ColliderType.Grid);
            if (t != null) faces.Add(t);
        }
        var rng = new System.Random(seed);
        m.Walls.CompressBounds();
        var b = m.Walls.cellBounds;
        var changes = new List<(Vector3Int, Tile)>();
        for (int x = b.xMin; x < b.xMax; x++)
        for (int y = b.yMin; y < b.yMax; y++)
        {
            var c = new Vector3Int(x, y, 0);
            if (m.Walls.GetTile(c) != wall) continue;
            var below = m.Walls.GetTile(c + Vector3Int.down);
            bool wallBelow = below == wall || below == top;
            if (wallBelow && top != null) changes.Add((c, top));
            else if (faces.Count > 0 && rng.Next(100) < 18) changes.Add((c, faces[rng.Next(faces.Count)]));
        }
        foreach (var (c, t) in changes) m.Walls.SetTile(c, t);
    }

    /// Cambia al azar parte del suelo 'from' por variantes (porcentaje de cada una).
    static void VaryFloor(MapParts m, Tile from, int seed, params (string name, int percent)[] variants)
    {
        var tiles = new List<(Tile, int)>();
        foreach (var (n, p) in variants)
        {
            var t = ArtTile("Tiles", n, Tile.ColliderType.None);
            if (t != null) tiles.Add((t, p));
        }
        if (tiles.Count == 0) return;
        var rng = new System.Random(seed);
        m.Floor.CompressBounds();
        var b = m.Floor.cellBounds;
        for (int x = b.xMin; x < b.xMax; x++)
        for (int y = b.yMin; y < b.yMax; y++)
        {
            var c = new Vector3Int(x, y, 0);
            if (m.Floor.GetTile(c) != from) continue;
            int roll = rng.Next(100), acc = 0;
            foreach (var (t, p) in tiles)
            {
                acc += p;
                if (roll < acc) { m.Floor.SetTile(c, t); break; }
            }
        }
    }

    /// Objeto que estorba (barril, columna, cristal...): casilla con colisión sobre el suelo, que se conserva.
    static void Solid(MapParts m, string name, int x, int y)
    {
        var tile = AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/decor_{name}.asset") ?? ArtTile("Decor", name, Tile.ColliderType.Grid);
        var c = new Vector3Int(x, y, 0);
        if (tile == null || m.Walls.HasTile(c) || !m.Floor.HasTile(c)) return;
        // No tapa puntos de aparición, runas, cajas ni cofres.
        var center = (Vector2)m.Root.transform.position + new Vector2(x + 0.5f, y + 0.5f);
        foreach (var t in m.Root.GetComponentsInChildren<Transform>())
        {
            if (t.childCount > 0 || t.GetComponent<Renderer>() != null || t.GetComponent<Tilemap>() != null) continue;
            if (Vector2.Distance(t.position, center) < 1.6f) return;
        }
        m.Walls.SetTile(c, tile);
    }

    static Transform DecorRoot(MapParts m)
    {
        var t = m.Root.transform.Find("Decor");
        if (t != null) return t;
        var go = new GameObject("Decor");
        go.transform.SetParent(m.Root.transform, false);
        return go.transform;
    }

    /// Decoración sin colisión (huesos, escombros, raíles en el suelo; antorchas y estandartes en los muros).
    static GameObject Prop(MapParts m, string name, Vector2 pos, int order)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{NewArtDir}/Decor/{name}.png");
        if (sprite == null) return null;
        var go = new GameObject(name);
        go.transform.SetParent(DecorRoot(m), false);
        go.transform.localPosition = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return go;
    }

    /// Antorcha en la cara de un muro, con una luz cálida pequeña.
    static void Torch(MapParts m, int x, int y)
    {
        var go = Prop(m, "torch", new Vector2(x + 0.5f, y + 0.4f), WallDecorOrder);
        if (go == null) return;
        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = new Color(1f, 0.7f, 0.4f);
        light.intensity = 0.7f;
        light.pointLightOuterRadius = 3.5f;
        light.pointLightInnerRadius = 0.3f;
    }

    /// Antorchas en la cara inferior de los muros horizontales: cada 'step' casillas donde haya suelo debajo.
    static void TorchesOnRow(MapParts m, int y, int xFrom, int xTo, int step)
    {
        for (int x = xFrom; x <= xTo; x += step)
        {
            var c = new Vector3Int(x, y, 0);
            if (m.Walls.HasTile(c) && m.Floor.HasTile(c + Vector3Int.down) && !m.Walls.HasTile(c + Vector3Int.down)) Torch(m, x, y);
        }
    }

    /// Decoración de suelo esparcida al azar por las casillas libres que cumplen 'where'.
    static void Scatter(MapParts m, int seed, int count, string[] names, System.Func<int, int, bool> where)
    {
        var rng = new System.Random(seed);
        m.Floor.CompressBounds();
        var b = m.Floor.cellBounds;
        for (int i = 0, tries = 0; i < count && tries < count * 40; tries++)
        {
            int x = rng.Next(b.xMin, b.xMax), y = rng.Next(b.yMin, b.yMax);
            var c = new Vector3Int(x, y, 0);
            if (!m.Floor.HasTile(c) || m.Walls.HasTile(c) || !where(x, y)) continue;
            Prop(m, names[rng.Next(names.Length)], new Vector2(x + 0.5f, y + 0.5f), GroundDecorOrder);
            i++;
        }
    }

    // ---------- Cada mapa ----------

    static void DecorTestRoom(MapParts m, Tile wall)
    {
        VaryFloor(m, AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/floor_a.asset"), 5, ("floor_c", 4), ("floor_moss", 3));
        int x0 = -RoomWidth / 2, y0 = -RoomHeight / 2;
        TorchesOnRow(m, y0 + RoomHeight - 1, x0 + 3, x0 + RoomWidth - 3, 8);
        Solid(m, "barrel", x0 + 1, y0 + RoomHeight - 2);
        Solid(m, "barrel", x0 + 2, y0 + RoomHeight - 2);
        Solid(m, "crate_stack", x0 + RoomWidth - 2, y0 + RoomHeight - 2);
        Solid(m, "barrel", x0 + RoomWidth - 2, y0 + 1);
        Solid(m, "crate_stack", x0 + 1, y0 + 1);
        Scatter(m, 11, 10, new[] { "rubble", "bones" }, (x, y) => true);
        DressWalls(m, wall, 3);
    }

    static void DecorFortress(MapParts m, Tile wall)
    {
        VaryFloor(m, AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/floor_a.asset"), 21, ("floor_c", 4), ("floor_moss", 4), ("floor_cobble", 3));
        // Antorchas en el muro norte y en los separadores de carriles; estandartes en cada base.
        TorchesOnRow(m, 34, -52, 52, 9);
        TorchesOnRow(m, 12, -40, 40, 10);
        TorchesOnRow(m, -13, -40, 40, 10);
        foreach (int x in new[] { -52, -47 }) Prop(m, "banner_blue", new Vector2(x + 0.5f, 34.3f), WallDecorOrder);
        foreach (int x in new[] { 46, 51 }) Prop(m, "banner_red", new Vector2(x + 0.5f, 34.3f), WallDecorOrder);
        // Barriles y cajas apiladas en las esquinas de los carriles, simétricos.
        var solids = new (string, int, int)[]
        {
            ("barrel", -41, 33), ("barrel", -40, 33), ("crate_stack", -41, 31),
            ("barrel", -41, -34), ("crate_stack", -40, -34), ("barrel", -41, -32),
            ("barrel", -20, 13), ("barrel", -20, -14), ("crate_stack", -33, 13), ("crate_stack", -33, -14),
        };
        foreach (var (n, x, y) in solids)
        {
            Solid(m, n, x, y);
            Solid(m, n, -x - 1, y);
        }
        Scatter(m, 23, 40, new[] { "rubble", "bones", "rubble" }, (x, y) => x > -42 && x < 41);
        DressWalls(m, wall, 9);
    }

    static void DecorColiseum(MapParts m, Tile wall)
    {
        // Columnas a la salida de la arena y un pozo por sector; decoración propia de cada sector.
        foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
        {
            int X(int x) => sx > 0 ? x : -x - 1;
            int Y(int y) => sy > 0 ? y : -y - 1;
            Solid(m, "column", X(9), Y(9));
            // Sector: (+,+) mina, (-,+) bosque, (-,-) pantano, (+,-) nieve.
            string solid = sx > 0 ? (sy > 0 ? "crate_stack" : "crystal") : (sy > 0 ? "stump" : "stump");
            foreach (var (x, y) in new[] { (40, 30), (30, 40), (9, 38), (38, 9), (22, 28), (28, 22) })
                Solid(m, solid, X(x), Y(y));
            if (sx > 0 && sy > 0) Solid(m, "barrel", X(41), Y(30));
            if (sx < 0 && sy < 0) Solid(m, "well", X(36), Y(36));
        }
        // Raíles de la mina: una vía recta de 8 casillas.
        for (int y = 8; y < 17; y++) Prop(m, "rails", new Vector2(42.5f, y + 0.5f), GroundDecorOrder);
        Scatter(m, 31, 18, new[] { "rubble", "rubble", "bones" }, (x, y) => x >= 0 && y >= 0 && Mathf.Sqrt(x * x + y * y) > 13);
        Scatter(m, 32, 16, new[] { "bones", "rubble" }, (x, y) => x < 0 && y < 0 && Mathf.Sqrt(x * x + y * y) > 13);
        Scatter(m, 33, 4, new[] { "bones" }, (x, y) => Mathf.Sqrt((x + 0.5f) * (x + 0.5f) + (y + 0.5f) * (y + 0.5f)) < 9f && Mathf.Abs(x) > 2);
        TorchesOnRow(m, 44, -42, 42, 9);
        DressWalls(m, wall, 17);
    }
}
