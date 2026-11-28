"""Convierte las hojas generadas por IA (Assets/_Game/Art/raw) en sprites del juego.

Pasos por hoja:
  1. Quita el fondo magenta, incluido el halo rosado que deja la IA alrededor del dibujo.
  2. Borra las líneas de cuadrícula (rectas oscuras muy largas).
  3. Personajes: separa filas y fotogramas por las franjas vacías entre ellos.
     Armas: cada arma es una mancha conectada.
  4. Reduce cada dibujo a su tamaño de juego, tomando el color del centro de cada bloque.
     La escala no sale de la imagen (cada IA dibuja con un tamaño de píxel distinto):
     sale de una altura objetivo para los personajes y de una longitud objetivo para cada arma,
     así todo el juego tiene la misma densidad de píxeles.
  5. Personajes: centra cada fotograma en un lienzo común con los pies a la misma altura.

Uso:
  python -I Tools/art_pipeline.py            procesa todo lo configurado en JOBS
  python -I Tools/art_pipeline.py --debug    además guarda una vista previa ampliada en Logs/art_preview
"""
import sys
from collections import Counter
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
RAW = ROOT / "Assets/_Game/Art/raw"
OUT = ROOT / "Assets/_Game/Art"
PREVIEW = ROOT / "Logs/art_preview"
DEBUG = "--debug" in sys.argv


# ---------- Limpieza ----------

def load_rgba(path: Path) -> np.ndarray:
    return np.array(Image.open(path).convert("RGBA")).astype(np.int16)


def magenta_mask(a: np.ndarray) -> np.ndarray:
    """True donde hay fondo: magenta puro o tonos rosados con poco verde (halos)."""
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    pure = (r > 200) & (b > 200) & (g < 90)
    halo = (r > 150) & (b > 150) & (g < 0.55 * np.minimum(r, b))
    return pure | halo | (a[..., 3] < 128)


def remove_grid_lines(opaque: np.ndarray, dark: np.ndarray, min_run: int = 220) -> np.ndarray:
    """Borra rectas oscuras de más de min_run píxeles (la cuadrícula que dibuja la IA)."""
    out = opaque.copy()
    h, w = opaque.shape
    for y in range(h):
        row = dark[y]
        x = 0
        while x < w:
            if row[x]:
                start = x
                while x < w and row[x]:
                    x += 1
                if x - start >= min_run:
                    out[y, start:x] = False
            else:
                x += 1
    for x in range(w):
        col = dark[:, x]
        y = 0
        while y < h:
            if col[y]:
                start = y
                while y < h and col[y]:
                    y += 1
                if y - start >= min_run:
                    out[start:y, x] = False
            else:
                y += 1
    return out


def components(mask: np.ndarray, min_pixels: int = 150):
    """Manchas conectadas (8 vecinos). Devuelve cajas (x0, y0, x1, y1, píxeles)."""
    h, w = mask.shape
    seen = np.zeros_like(mask, dtype=bool)
    boxes = []
    ys, xs = np.nonzero(mask)
    for sy, sx in zip(ys, xs):
        if seen[sy, sx]:
            continue
        stack = [(sy, sx)]
        seen[sy, sx] = True
        x0 = x1 = sx
        y0 = y1 = sy
        n = 0
        while stack:
            y, x = stack.pop()
            n += 1
            x0, x1, y0, y1 = min(x0, x), max(x1, x), min(y0, y), max(y1, y)
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        stack.append((ny, nx))
        if n >= min_pixels:
            boxes.append((x0, y0, x1 + 1, y1 + 1, n))
    return boxes


def merge_close(boxes, gap: int):
    """Une cajas que se tocan o están a menos de gap píxeles (trozos sueltos del mismo dibujo)."""
    boxes = [list(b) for b in boxes]
    changed = True
    while changed:
        changed = False
        for i in range(len(boxes)):
            for j in range(i + 1, len(boxes)):
                a, b = boxes[i], boxes[j]
                if a[0] - gap <= b[2] and b[0] - gap <= a[2] and a[1] - gap <= b[3] and b[1] - gap <= a[3]:
                    boxes[i] = [min(a[0], b[0]), min(a[1], b[1]), max(a[2], b[2]), max(a[3], b[3]), a[4] + b[4]]
                    boxes.pop(j)
                    changed = True
                    break
            if changed:
                break
    return [tuple(b) for b in boxes]


def group_rows(boxes, tolerance: int):
    """Agrupa cajas por filas según su centro vertical y ordena de izquierda a derecha."""
    rows = []
    for b in sorted(boxes, key=lambda b: (b[1] + b[3]) / 2):
        cy = (b[1] + b[3]) / 2
        if rows and abs(cy - rows[-1]["cy"]) < tolerance:
            rows[-1]["boxes"].append(b)
            rows[-1]["cy"] = np.mean([(c[1] + c[3]) / 2 for c in rows[-1]["boxes"]])
        else:
            rows.append({"cy": cy, "boxes": [b]})
    return [sorted(r["boxes"], key=lambda b: b[0]) for r in rows]


def bands(profile: np.ndarray, min_gap: int, min_size: int):
    """Tramos con contenido en un perfil booleano, uniendo huecos menores que min_gap."""
    out = []
    i, n = 0, len(profile)
    while i < n:
        if profile[i]:
            start = i
            while i < n and profile[i]:
                i += 1
            if out and start - out[-1][1] < min_gap:
                out[-1][1] = i
            else:
                out.append([start, i])
        else:
            i += 1
    return [b for b in out if b[1] - b[0] >= min_size]


def frame_boxes(opaque: np.ndarray, counts: list[int]):
    """Filas por franjas horizontales vacías; fotogramas por franjas verticales vacías.
    Si salen más trozos de los esperados en una fila, une el más estrecho con su vecino más cercano
    (motas de polvo, signos de daño)."""
    rows = bands(opaque.any(axis=1), min_gap=12, min_size=25)
    result = []
    for (y0, y1), expected in zip(rows, counts):
        segs = bands(opaque[y0:y1].any(axis=0), min_gap=22, min_size=3)
        while len(segs) > expected:
            k = min(range(len(segs)), key=lambda t: segs[t][1] - segs[t][0])
            left = segs[k][0] - segs[k - 1][1] if k > 0 else 10 ** 9
            right = segs[k + 1][0] - segs[k][1] if k + 1 < len(segs) else 10 ** 9
            j = k - 1 if left <= right else k + 1
            a, b = sorted((k, j))
            segs[a] = [segs[a][0], segs[b][1]]
            segs.pop(b)
        row = []
        for x0, x1 in segs:
            sub = opaque[y0:y1, x0:x1]
            ys = np.nonzero(sub.any(axis=1))[0]
            row.append((x0, y0 + ys[0], x1, y0 + ys[-1] + 1))
        result.append(row)
    return rows, result


# ---------- Tamaño del píxel de arte ----------

def block_size(a: np.ndarray, mask: np.ndarray) -> float:
    """Tamaño típico de los bloques: la moda de las rachas de color casi igual, en filas y columnas."""
    runs = Counter()
    def scan(lines, lmask):
        for line, m in zip(lines, lmask):
            run = 1
            for i in range(1, len(line)):
                if m[i] and m[i - 1] and np.abs(line[i, :3] - line[i - 1, :3]).max() < 18:
                    run += 1
                else:
                    if 4 <= run <= 24:
                        runs[run] += 1
                    run = 1
    step = max(1, a.shape[0] // 300)
    scan(a[::step], mask[::step])
    scan(np.transpose(a, (1, 0, 2))[::step], mask.T[::step])
    # La moda suele ser el bloque; se suaviza con los vecinos para no caer en un pico suelto.
    best = max(range(4, 25), key=lambda s: runs[s - 1] * 0.5 + runs[s] + runs[s + 1] * 0.5)
    return float(best)


def downsample(a: np.ndarray, mask: np.ndarray, box, size: float) -> Image.Image:
    """Toma el color del centro de cada bloque de "size" píxeles. Transparente si el centro es fondo."""
    x0, y0, x1, y1 = box[:4]
    w = max(1, round((x1 - x0) / size))
    h = max(1, round((y1 - y0) / size))
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = out.load()
    sx = (x1 - x0) / w
    sy = (y1 - y0) / h
    for j in range(h):
        for i in range(w):
            cx = int(x0 + (i + 0.5) * sx)
            cy = int(y0 + (j + 0.5) * sy)
            # Mayoría en un 3x3 alrededor del centro para no caer justo en un borde.
            ys = slice(max(0, cy - 1), cy + 2)
            xs = slice(max(0, cx - 1), cx + 2)
            m = mask[ys, xs]
            if m.mean() < 0.5:
                continue
            c = a[ys, xs][m].mean(axis=0)
            px[i, j] = (int(c[0]), int(c[1]), int(c[2]), 255)
    return out


def downsample_mode(a: np.ndarray, mask: np.ndarray, box, w: int, h: int) -> Image.Image:
    """Reduce a w x h tomando en cada bloque el color más repetido (cuantizado a 16 niveles).
    Transparente si menos del 30% del bloque es dibujo. Conserva líneas finas mejor que el centro."""
    x0, y0, x1, y1 = box[:4]
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = out.load()
    sx = (x1 - x0) / w
    sy = (y1 - y0) / h
    for j in range(h):
        for i in range(w):
            bx0, bx1 = int(x0 + i * sx), max(int(x0 + i * sx) + 1, int(x0 + (i + 1) * sx))
            by0, by1 = int(y0 + j * sy), max(int(y0 + j * sy) + 1, int(y0 + (j + 1) * sy))
            m = mask[by0:by1, bx0:bx1]
            if m.mean() < 0.3:
                continue
            cols = a[by0:by1, bx0:bx1][m][:, :3]
            q = (cols // 16).astype(np.int32)
            keys = q[:, 0] * 256 + q[:, 1] * 16 + q[:, 2]
            vals, counts = np.unique(keys, return_counts=True)
            top = vals[np.argmax(counts)]
            c = cols[keys == top].mean(axis=0)
            px[i, j] = (int(c[0]), int(c[1]), int(c[2]), 255)
    return out


def fix_magenta_fringe(img: Image.Image) -> Image.Image:
    """Los bordes mezclados con el fondo quedan morados oscuros: pasan al color de contorno."""
    a = np.array(img).astype(np.int16)
    r, g, b, al = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    fringe = (al > 0) & (np.abs(r - b) < 35) & (r > g + 45) & (b > g + 45) & (r < 200)
    a[fringe] = (26, 20, 34, 255)
    return Image.fromarray(a.astype(np.uint8))


def heal_gaps(img: Image.Image) -> Image.Image:
    """Rellena huecos de 1 píxel entre dos píxeles opacos en horizontal (cortes de la cuadrícula)."""
    a = np.array(img)
    op = a[..., 3] > 0
    h, w = op.shape
    for y in range(h):
        for x in range(1, w - 1):
            if not op[y, x] and op[y, x - 1] and op[y, x + 1]:
                a[y, x] = ((a[y, x - 1].astype(int) + a[y, x + 1].astype(int)) // 2).astype(np.uint8)
                a[y, x, 3] = 255
    return Image.fromarray(a)


def remove_grid_remains(img: Image.Image) -> Image.Image:
    """Quita columnas sueltas de 1 píxel oscuro con aire a ambos lados (restos de la cuadrícula)."""
    a = np.array(img)
    for _ in range(2):
        op = a[..., 3] > 0
        lum = a[..., :3].astype(int).mean(axis=2)
        h, w = op.shape
        for y in range(h):
            for x in range(w):
                if not op[y, x] or lum[y, x] > 70:
                    continue
                left = x > 0 and op[y, x - 1]
                right = x < w - 1 and op[y, x + 1]
                if not left and not right:
                    a[y, x] = 0
    return Image.fromarray(a)


def remove_specks(img: Image.Image) -> Image.Image:
    """Quita píxeles opacos sueltos sin ningún vecino opaco (restos de halo o líneas)."""
    a = np.array(img)
    op = a[..., 3] > 0
    h, w = op.shape
    for y in range(h):
        for x in range(w):
            if not op[y, x]:
                continue
            n = op[max(0, y - 1):y + 2, max(0, x - 1):x + 2].sum() - 1
            if n == 0:
                a[y, x] = 0
    return Image.fromarray(a)


# ---------- Trabajos ----------

def prepare(path: Path, grid_lines: bool):
    a = load_rgba(path)
    bg = magenta_mask(a)
    opaque = ~bg
    if grid_lines:
        lum = a[..., :3].mean(axis=2)
        opaque = remove_grid_lines(opaque, opaque & (lum < 70))
    return a, opaque


def place_on_canvas(frames, canvas_w, canvas_h, baseline):
    """Centra cada fotograma en horizontal y apoya su borde inferior en la línea de los pies."""
    out = []
    for f in frames:
        c = Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))
        x = (canvas_w - f.width) // 2
        y = canvas_h - baseline - f.height
        c.paste(f, (x, max(0, y)), f)
        out.append(c)
    return out


def character(name: str, rows_spec: dict[str, int], body_height: int = 24, portrait_size: int = 32):
    """Hoja de personaje: filas reposo, andar, daño, muerte y retrato.
    La escala se elige para que el personaje de pie mida body_height píxeles de arte."""
    src = RAW / f"{name}_sheet.png"
    a, opaque = prepare(src, grid_lines=False)
    names = list(rows_spec)
    _, rows = frame_boxes(opaque, list(rows_spec.values()))
    idle_h = np.median([b[3] - b[1] for b in rows[0]])
    size = idle_h / body_height
    print(f"{name}: filas={[len(r) for r in rows]} esperado={list(rows_spec.values())} escala={size:.2f}px por píxel de arte")
    frames = {}
    for anim, row in zip(names, rows):
        if anim == "portrait":
            b = row[0]
            psize = max(b[2] - b[0], b[3] - b[1]) / portrait_size
            frames[anim] = [fix_magenta_fringe(remove_specks(downsample(a, opaque, b, psize)))]
        else:
            frames[anim] = [fix_magenta_fringe(remove_specks(downsample(a, opaque, b, size))) for b in row]
    body = [f for k in names if k != "portrait" for f in frames.get(k, [])]
    cw = max(f.width for f in body) + 2
    ch = max(f.height for f in body) + 2
    cw += cw % 2
    folder = OUT / "Chars" / name
    folder.mkdir(parents=True, exist_ok=True)
    for old in folder.glob("*.png"):
        old.unlink()
    for anim in names:
        if anim == "portrait":
            for i, f in enumerate(frames.get(anim, [])):
                f.save(folder / f"portrait_{i}.png")
            continue
        for i, f in enumerate(place_on_canvas(frames.get(anim, []), cw, ch, baseline=1)):
            f.save(folder / f"{anim}_{i}.png")
    print(f"  lienzo {cw}x{ch}; " + ", ".join(f"{k}={len(v)}x{v[0].size}" for k, v in frames.items() if v))
    if DEBUG:
        preview(name, frames)


def weapons(sheet: str, targets: dict[str, int], crops: list[tuple[int, int, int, int]] | None = None,
            erase: list[tuple[int, int, int, int]] = ()):
    """Hoja de armas. Sin crops, cada arma es una mancha conectada (ordenadas por filas).
    Con crops, cada arma es el dibujo dentro de su recorte (para hojas con cuadrícula).
    targets: nombre del arma y su longitud en píxeles de arte."""
    src = RAW / f"{sheet}.png"
    a, opaque = prepare(src, grid_lines=False)
    for x0, y0, x1, y1 in erase:
        opaque[y0:y1, x0:x1] = False
    if crops is None:
        boxes = merge_close(components(opaque, min_pixels=600), gap=24)
        boxes = sorted(boxes, key=lambda b: -b[4])[:len(targets)]
        ordered = [b for r in group_rows(boxes, tolerance=90) for b in r]
    else:
        ordered = []
        lum = a[..., :3].mean(axis=2)
        for x0, y0, x1, y1 in crops:
            sub = opaque[y0:y1, x0:x1]
            # Columnas de cuadrícula: casi enteras opacas y oscuras de arriba abajo del recorte.
            dark = sub & (lum[y0:y1, x0:x1] < 70)
            for cx in np.nonzero(dark.mean(axis=0) > 0.55)[0]:
                sub[dark[:, cx], cx] = False
            ys, xs = np.nonzero(sub)
            ordered.append((x0 + xs.min(), y0 + ys.min(), x0 + xs.max() + 1, y0 + ys.max() + 1))
    print(f"{sheet}: armas={len(ordered)}")
    folder = OUT / "Weapons"
    folder.mkdir(parents=True, exist_ok=True)
    result = {}
    for (n, length), b in zip(targets.items(), ordered):
        bw, bh = b[2] - b[0], b[3] - b[1]
        w = length
        h = max(1, round(bh * length / bw))
        img = downsample_mode(a, opaque, b, w, h)
        img = fix_magenta_fringe(remove_specks(heal_gaps(remove_grid_remains(img))))
        bbox = img.getbbox()
        if bbox:
            img = img.crop(bbox)
        img.save(folder / f"{n}.png")
        result[n] = [img]
        print(f"  {n}: {img.size}")
    if DEBUG:
        preview(sheet, result)


def preview(name: str, frames: dict):
    """Vista ampliada x6 de todos los fotogramas sobre gris, para revisar a ojo."""
    PREVIEW.mkdir(parents=True, exist_ok=True)
    rows = list(frames.values())
    cell_w = max(f.width for r in rows for f in r) + 2
    cell_h = max(f.height for r in rows for f in r) + 2
    cols = max(len(r) for r in rows)
    sheet = Image.new("RGBA", (cols * cell_w, len(rows) * cell_h), (70, 66, 80, 255))
    for j, r in enumerate(rows):
        for i, f in enumerate(r):
            sheet.paste(f, (i * cell_w + 1, j * cell_h + 1), f)
    sheet = sheet.resize((sheet.width * 6, sheet.height * 6), Image.NEAREST)
    sheet.save(PREVIEW / f"{name}.png")


ANIMS = {"idle": 4, "walk": 6, "hurt": 2, "death": 5, "portrait": 1}

if __name__ == "__main__":
    character("knight", ANIMS)
    character("mage", ANIMS)
    weapons("knight_weapons", {"espada_larga": 20, "mandoble": 24, "hacha_guerra": 18, "juramento_alba": 24})
    # La hoja del mago trae cuadrícula, un caballero tumbado bajo el bastón de meteoros y una nube suelta:
    # cada arma se recorta a mano y se borran los restos.
    weapons("mage_weapons", {"baston_arcano": 30, "baston_escarcha": 30, "varita_rayo": 18, "baston_meteoros": 32},
            crops=[(130, 100, 1265, 312), (130, 480, 1265, 700), (130, 840, 870, 1050), (130, 1195, 1600, 1550)],
            erase=[(455, 1428, 790, 1530)])
