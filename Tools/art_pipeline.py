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


def downsample_mode(a: np.ndarray, mask: np.ndarray, box, w: int, h: int, cover: float = 0.3) -> Image.Image:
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
            if m.mean() < cover:
                continue
            cols = a[by0:by1, bx0:bx1][m][:, :3]
            q = (cols // 16).astype(np.int32)
            keys = q[:, 0] * 256 + q[:, 1] * 16 + q[:, 2]
            vals, counts = np.unique(keys, return_counts=True)
            order = np.argsort(-counts)
            top = vals[order[0]]
            c = cols[keys == top].mean(axis=0)
            # En armas finas el contorno gana casi siempre: si el segundo color es claro y abundante, va él.
            if c.mean() < 55 and len(order) > 1 and counts[order[1]] >= 0.6 * counts[order[0]]:
                c2 = cols[keys == vals[order[1]]].mean(axis=0)
                if c2.mean() > 70:
                    c = c2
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
        r, g, b = a[..., 0], a[..., 1], a[..., 2]
        lum = a[..., :3].mean(axis=2)
        # La cuadrícula es morada oscura y se funde con el magenta: casi sin verde.
        purple = (g < 0.4 * np.minimum(r, b)) & (r > 12)
        opaque &= ~(purple & (r > 100) & (b > 100))
        line = opaque & ((lum < 70) | purple)
        opaque = remove_grid_lines(opaque, line)
        # Lo que queda pegado a la línea (1 o 2 píxeles de borde fundido) también se va.
        opaque = remove_grid_lines(opaque, opaque & purple, min_run=120)
    return a, opaque


def grid_cells(a: np.ndarray, opaque: np.ndarray, margin: int = 14):
    """Hojas con cuadrícula dibujada: cada celda limitada por líneas oscuras es un fotograma.
    Devuelve filas de cajas con el dibujo de cada celda (sin celdas vacías) y lo que queda debajo
    de la última línea (el retrato)."""
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    lum = a[..., :3].mean(axis=2)
    line = (lum < 90) & (g < 0.45 * np.minimum(r, b) + 4)
    h, w = line.shape
    def longest(v):
        best = run = 0
        for x in v:
            run = run + 1 if x else 0
            best = max(best, run)
        return best
    # Una línea de la cuadrícula es una racha seguida de más de 500 píxeles; las botas no llegan.
    hlines = bands(np.array([longest(row) > 500 for row in line]), min_gap=8, min_size=2)
    out = []
    for (_, y0), (y1, _) in zip(hlines, hlines[1:]):
        if y1 - y0 < 60:
            continue
        vl = bands(line[y0:y1].mean(axis=0) > 0.85, min_gap=8, min_size=2)
        row = []
        for (_, x0), (x1, _) in zip(vl, vl[1:]):
            cx0, cx1, cy0, cy1 = x0 + margin, x1 - margin, y0 + margin, y1 - margin
            sub = opaque[cy0:cy1, cx0:cx1] & ~line[cy0:cy1, cx0:cx1]
            if sub.sum() < 200:
                continue
            ys, xs = np.nonzero(sub)
            row.append((cx0 + xs.min(), cy0 + ys.min(), cx0 + xs.max() + 1, cy0 + ys.max() + 1))
        out.append(row)
    below = opaque.copy()
    below[:hlines[-1][1] + margin] = False
    ys, xs = np.nonzero(below)
    portrait = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1) if len(ys) else None
    return out, portrait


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


def character(name: str, rows_spec: dict[str, int], body_height: int = 24, portrait_size: int = 32,
              grid_lines: bool = False):
    """Hoja de personaje: filas reposo, andar, daño, muerte y retrato.
    La escala se elige para que el personaje de pie mida body_height píxeles de arte."""
    src = RAW / f"{name}_sheet.png"
    a, opaque = prepare(src, grid_lines=grid_lines)
    names = list(rows_spec)
    if grid_lines:
        rows, portrait = grid_cells(a, opaque)
        rows = rows[:len(names) - 1] + [[portrait]]
    else:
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
            erase: list[tuple[int, int, int, int]] = (), grid_lines: bool = False,
            rotate: dict[str, float] | None = None, flip: tuple[str, ...] = (), pink: bool = True,
            cover: float = 0.3):
    """Hoja de armas. Sin crops, cada arma es una mancha conectada (ordenadas por filas).
    Con crops, cada arma es el dibujo dentro de su recorte (para hojas con cuadrícula o con restos).
    targets: nombre del arma y la longitud de su lado mayor en píxeles de arte.
    rotate: grados en sentido antihorario para armas dibujadas en diagonal (giro antes de reducir).
    flip: armas dibujadas mirando a la izquierda."""
    rotate = rotate or {}
    src = RAW / f"{sheet}.png"
    a, opaque = prepare(src, grid_lines=grid_lines)
    for x0, y0, x1, y1 in erase:
        opaque[y0:y1, x0:x1] = False
    if pink:
        # Brillos fundidos con el fondo: rosas con más azul que verde.
        r, g, b = a[..., 0], a[..., 1], a[..., 2]
        opaque &= ~((r > 180) & (b > 120) & (b > g + 40))
    if crops is None:
        boxes = merge_close(components(opaque, min_pixels=600), gap=24)
        boxes = sorted(boxes, key=lambda b: -b[4])[:len(targets)]
        crops = [b[:4] for r in group_rows(boxes, tolerance=90) for b in r]
    print(f"{sheet}: armas={len(crops)}")
    folder = OUT / "Weapons"
    folder.mkdir(parents=True, exist_ok=True)
    lum = a[..., :3].mean(axis=2)
    result = {}
    for (n, length), (x0, y0, x1, y1) in zip(targets.items(), crops):
        sa = a[y0:y1, x0:x1].copy()
        sub = opaque[y0:y1, x0:x1].copy()
        # Columnas de cuadrícula: casi enteras opacas y oscuras de arriba abajo del recorte.
        dark = sub & (lum[y0:y1, x0:x1] < 70)
        for cx in np.nonzero(dark.mean(axis=0) > 0.55)[0]:
            sub[dark[:, cx], cx] = False
        if n in rotate:
            rgba = sa.clip(0, 255).astype(np.uint8)
            rgba[..., 3] = np.where(sub, 255, 0)
            im = Image.fromarray(rgba).rotate(rotate[n], resample=Image.NEAREST, expand=True)
            sa = np.array(im).astype(np.int16)
            sub = sa[..., 3] > 0
        ys, xs = np.nonzero(sub)
        b = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
        bw, bh = b[2] - b[0], b[3] - b[1]
        if bw >= bh:
            w, h = length, max(1, round(bh * length / bw))
        else:
            w, h = max(1, round(bw * length / bh)), length
        img = downsample_mode(sa, sub, b, w, h, cover)
        img = fix_magenta_fringe(remove_specks(heal_gaps(remove_grid_remains(img))))
        if n in flip:
            img = img.transpose(Image.FLIP_LEFT_RIGHT)
        bbox = img.getbbox()
        if bbox:
            img = img.crop(bbox)
        img.save(folder / f"{n}.png")
        result[n] = [img]
        print(f"  {n}: {img.size}")
    if DEBUG:
        preview(sheet, result)


def sprites(sheet: str, items: dict[str, tuple[tuple[int, int, int, int], int]], cover: float = 0.3,
            folder: Path | None = None, scale: int = 1):
    """Objetos sueltos de una hoja (efectos, objetos del mapa). items: nombre, recorte y lado mayor en
    píxeles de arte. Se guardan en Art/Fx."""
    a, opaque = prepare(RAW / f"{sheet}.png", grid_lines=False)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    # Brillos y halos fundidos con el magenta, claros u oscuros.
    opaque &= ~((r > 180) & (b > 120) & (b > g + 40))
    opaque &= ~((g < 0.5 * np.minimum(r, b)) & (r > 90) & (b > 90))
    folder = folder or OUT / "Fx"
    folder.mkdir(parents=True, exist_ok=True)
    result = {}
    for n, ((x0, y0, x1, y1), length) in items.items():
        sub = opaque[y0:y1, x0:x1]
        ys, xs = np.nonzero(sub)
        box = (x0 + xs.min(), y0 + ys.min(), x0 + xs.max() + 1, y0 + ys.max() + 1)
        bw, bh = box[2] - box[0], box[3] - box[1]
        w, h = (length, max(1, round(bh * length / bw))) if bw >= bh else (max(1, round(bw * length / bh)), length)
        img = fix_magenta_fringe(remove_specks(downsample_mode(a, opaque, box, w, h, cover)))
        bbox = img.getbbox()
        if bbox:
            img = img.crop(bbox)
        if scale > 1:
            img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
        img.save(folder / f"{n}.png")
        result[n] = [img]
        print(f"  {n}: {img.size}")
    if DEBUG:
        preview(sheet, result)
    return result


def darken(name: str, new: str, factor: float = 0.6):
    """Copia oscurecida de un sprite de Fx (cofre abierto y vacío mientras no haya dibujo propio)."""
    img = Image.open(OUT / "Fx" / f"{name}.png").convert("RGBA")
    a = np.array(img).astype(np.float32)
    a[..., :3] *= factor
    Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(OUT / "Fx" / f"{new}.png")


def tint(name: str, color: tuple[int, int, int], alpha: float = 1.0):
    """Pasa un sprite de Fx a un solo tono conservando la luz (zonas con halo rosado) y baja su opacidad."""
    path = OUT / "Fx" / f"{name}.png"
    a = np.array(Image.open(path).convert("RGBA")).astype(np.float32)
    lum = a[..., :3].mean(axis=2, keepdims=True) / 255.0
    a[..., :3] = np.clip(lum * 1.3, 0, 1) * np.array(color, dtype=np.float32)
    a[..., 3] *= alpha
    Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(path)


def fx_f7():
    """Proyectiles, zonas y objetos del mapa de F7 (effects2.png y ui2-props.png, 2048x2048)."""
    sprites("effects2", {
        "arrow": ((80, 170, 610, 290), 12),
        "bolt": ((760, 180, 1250, 280), 10),
        "poison_orb": ((1520, 70, 1840, 400), 8),
        "shadow_orb": ((170, 520, 520, 870), 10),
        "bullet": ((860, 620, 1170, 760), 5),
        "poison_cloud": ((1550, 575, 1795, 825), 32),
        "consecration": ((95, 1060, 585, 1345), 40),
        "aegis": ((1455, 1515, 1895, 1955), 18),
        "heal": ((175, 1575, 505, 1905), 9),
    }, cover=0.25)
    sprites("ui2-props", {
        "trap": ((145, 200, 395, 340), 12),
        "turret": ((650, 110, 950, 410), 14),
        "crate": ((1120, 140, 1370, 390), 14),
        "crate_cracked": ((1400, 140, 1650, 390), 14),
        "chest": ((120, 580, 420, 860), 16),
        "central_chest": ((590, 550, 1010, 880), 24),
        "shard": ((1300, 570, 1460, 830), 8),
        "health_orb": ((1710, 580, 1850, 720), 7),
        "energy_orb": ((1630, 720, 1770, 860), 7),
    })
    tint("consecration", (255, 214, 110), 0.6)
    tint("poison_cloud", (130, 235, 90), 0.75)
    darken("chest", "chest_open")
    # Hojas de F2 (effects.png y ui.png): lo que se usa como sprite fijo.
    sprites("effects", {
        "arcane_orb": ((330, 34, 490, 190), 7),
        "hit_spark": ((540, 890, 670, 1020), 7),
        "shield": ((530, 1520, 670, 1680), 12),
        "rune": ((540, 1690, 660, 1834), 9),
    })
    sprites("ui", {"crosshair": ((890, 1190, 1160, 1460), 11)})
    darken("central_chest", "central_chest_open")


def tiles(sheet: str, items: dict[str, tuple[tuple[int, int, int, int], float]], size: int = 16,
          shade: dict[str, float] | None = None):
    """Casillas de 16x16. Cada recorte se encoge por dentro (inset, fracción por lado) para quitar el
    contorno y los bordes irregulares, así la casilla repite sin costuras visibles. Se guardan en Art/Tiles."""
    a = load_rgba(RAW / f"{sheet}.png")
    folder = OUT / "Tiles"
    folder.mkdir(parents=True, exist_ok=True)
    for n, ((x0, y0, x1, y1), inset) in items.items():
        dx, dy = int((x1 - x0) * inset), int((y1 - y0) * inset)
        box = (x0 + dx, y0 + dy, x1 - dx, y1 - dy)
        mask = np.ones(a.shape[:2], dtype=bool)
        img = downsample_mode(a, mask, box, size, size, 0.0)
        # Suelos claros se oscurecen para que los héroes destaquen.
        if shade and n in shade:
            arr = np.array(img).astype(np.float32)
            arr[..., :3] *= shade[n]
            img = Image.fromarray(arr.clip(0, 255).astype(np.uint8))
        img.save(folder / f"{n}.png")
        print(f"  {n}: {img.size}")


def floor_tiles(sheet: str, items: dict[str, tuple[tuple[int, int, int, int], float, float]], size: int = 16):
    """Suelos con textura: el recorte se reduce por promedio (BOX) y se refuerza el contraste alrededor del
    color medio, para que los suelos casi lisos (nieve, arena) no queden de un solo color.
    items: nombre, recorte, oscurecido y refuerzo de contraste."""
    img_all = Image.open(RAW / f"{sheet}.png").convert("RGB")
    folder = OUT / "Tiles"
    for n, ((x0, y0, x1, y1), shade, contrast) in items.items():
        dx, dy = int((x1 - x0) * 0.13), int((y1 - y0) * 0.13)
        crop = img_all.crop((x0 + dx, y0 + dy, x1 - dx, y1 - dy)).resize((size, size), Image.BOX)
        arr = np.array(crop).astype(np.float32)
        mean = arr.reshape(-1, 3).mean(axis=0)
        arr = mean + (arr - mean) * contrast
        # Ruido fijo de 1 píxel para romper las superficies lisas.
        rng = np.random.default_rng(abs(hash(n)) % 2**32)
        arr += rng.integers(-1, 2, size=(size, size, 1)) * 4.0
        arr *= shade
        Image.fromarray(np.concatenate([arr.clip(0, 255), np.full((size, size, 1), 255.0)], axis=2).astype(np.uint8)).save(folder / f"{n}.png")
        print(f"  {n}")


def tiles_maps():
    """Suelos y muros de la Fortaleza y del Coliseo (2048x2048)."""
    tiles("tiles_fortress", {
        "floor_a": ((120, 80, 376, 364), 0.08),
        "floor_b": ((444, 80, 704, 364), 0.08),
        "floor_blue": ((120, 406, 376, 660), 0.08),
        "floor_red": ((1054, 406, 1312, 660), 0.08),
        "wall": ((120, 694, 376, 940), 0.03),
        "wall_2": ((445, 694, 708, 938), 0.03),
        "wall_3": ((742, 694, 993, 938), 0.03),
        "wall_4": ((1053, 694, 1314, 938), 0.03),
        "floor_c": ((731, 85, 993, 366), 0.08),
        "floor_moss": ((1053, 85, 1314, 366), 0.08),
        "floor_cobble": ((1378, 85, 1641, 366), 0.08),
    }, shade={"floor_a": 0.6, "floor_b": 0.6, "floor_c": 0.6, "floor_moss": 0.6, "floor_cobble": 0.6,
              "floor_blue": 0.7, "floor_red": 0.7})
    # Parte alta del muro (el remate gris del dibujo): casillas de muro con otro muro debajo.
    # Color medio del remate con motas fijas más claras y más oscuras, sin franjas al apilarlo.
    wall = np.array(Image.open(OUT / "Tiles/wall.png").convert("RGB")).astype(np.float32)
    cap = wall[1:4].reshape(-1, 3).mean(axis=0) * 0.92
    rng = np.random.default_rng(7)
    noise = rng.choice([-10.0, 0.0, 0.0, 0.0, 6.0], size=(16, 16, 1))
    top = np.concatenate([(cap + noise).clip(0, 255), np.full((16, 16, 1), 255.0)], axis=2)
    Image.fromarray(top.astype(np.uint8)).save(OUT / "Tiles/wall_top.png")
    # Bloques de cobertura de cada sector del Coliseo (casillas con colisión).
    tiles("tiles_coliseum", {
        "block_forest": ((1320, 69, 1632, 360), 0.04),
        "block_mine": ((1320, 424, 1632, 726), 0.04),
        "block_swamp": ((1071, 769, 1304, 1065), 0.04),
        "block_snow": ((1320, 1145, 1632, 1447), 0.04),
    }, shade={"block_forest": 0.85, "block_snow": 0.8})
    cols = [(90, 400), (411, 731), (735, 1055)]
    rows = {"forest": (80, 380, 0.75, 1.6), "mine": (424, 724, 0.8, 1.5), "swamp": (780, 1070, 0.85, 1.4),
            "snow": (1156, 1444, 0.62, 2.6), "sand": (1540, 1840, 0.68, 3.0)}
    items = {}
    for name, (y0, y1, shade, contrast) in rows.items():
        for i, (x0, x1) in enumerate(cols):
            items[f"floor_{name}" + ("" if i == 0 else f"_{i + 1}")] = ((x0, y0, x1, y1), shade, contrast)
    floor_tiles("tiles_coliseum", items)


def decor():
    """Objetos de decoración de los mapas (sin colisión salvo los que se colocan como casilla)."""
    folder = OUT / "Decor"
    sprites("tiles_fortress", {
        "torch": ((519, 1155, 599, 1341), 10),
        "banner_blue": ((138, 1399, 350, 1659), 14),
        "banner_red": ((1076, 1399, 1283, 1659), 14),
        "crate_stack": ((111, 1712, 376, 1977), 18),
        "barrel": ((774, 1765, 933, 1972), 12),
        "rubble": ((1060, 1860, 1299, 1982), 12),
        "bones": ((1362, 1897, 1611, 1993), 12),
    }, folder=folder)
    sprites("tiles_coliseum", {
        "stump": ((1664, 101, 1929, 329), 14),
        "rails": ((1670, 424, 1929, 721), 16),
        "crystal": ((1675, 1124, 1924, 1426), 14),
        "column": ((1389, 1510, 1564, 1839), 18),
        "well": ((1643, 1537, 1956, 1839), 20),
    }, folder=folder)


def skill_icons():
    """Iconos de las 24 habilidades a partir de sprites ya hechos, centrados en 16x16 y guardados x3 en
    Resources/UI como skill_<habilidad>.png. Cada uno lleva un tinte de fondo con el color del efecto."""
    fx, wp, dc = OUT / "Fx", OUT / "Weapons", OUT / "Decor"
    ui = Image.open(RAW / "ui2-props.png").convert("RGBA")

    def framed(box):
        # Icono enmarcado de ui2-props: se quita el marco oscuro y se reduce a 14 px.
        return ui.crop(box).resize((14, 14), Image.BOX)

    def load(path):
        return Image.open(path).convert("RGBA")

    def tinted(img, color):
        a = np.array(img).astype(np.float32)
        lum = a[..., :3].mean(axis=2, keepdims=True)
        lum = lum / max(1.0, float(lum[a[..., 3] > 0].max()) if (a[..., 3] > 0).any() else 1.0)
        a[..., :3] = np.clip(0.25 + lum * 0.9, 0, 1) * np.array(color, dtype=np.float32)
        return Image.fromarray(a.clip(0, 255).astype(np.uint8))

    def rot(img):
        return img.rotate(45, expand=True, resample=Image.NEAREST)

    def arrows():
        arrow = load(fx / "arrow.png").rotate(-90, expand=True, resample=Image.NEAREST)
        canvas = Image.new("RGBA", (16, 16))
        for x, y in ((2, 0), (7, 3), (12, 0)):
            canvas.alpha_composite(arrow, (x - arrow.width // 2, y))
        return canvas

    src = {
        "Carga": (framed((112, 1055, 245, 1188)), (200, 80, 60)),
        "GritoDeGuerra": (framed((110, 1383, 240, 1470)), (200, 60, 60)),
        "MurallaDeEscudo": (load(UI_OUT / "skill_shield.png"), (110, 130, 170)),
        "NovaEscarcha": (load(dc / "crystal.png"), (90, 160, 220)),
        "EscudoMana": (tinted(load(fx / "shield.png"), (120, 170, 255)), (70, 90, 200)),
        "Parpadeo": (load(UI_OUT / "skill_blink.png"), (140, 90, 220)),
        "Juicio": (rot(load(wp / "maza_bendita.png")), (200, 160, 60)),
        "Bendicion": (ui.crop((1625, 1405, 1850, 1585)).resize((14, 11), Image.BOX), (220, 190, 90)),
        "Consagracion": (load(fx / "consecration.png"), (220, 180, 70)),
        "PasoSombrio": (tinted(load(fx / "shadow_orb.png"), (230, 180, 255)), (90, 50, 130)),
        "HojaEnvenenada": (rot(load(wp / "dagas_venenosas.png")), (80, 170, 70)),
        "Sombra": (tinted(load(OUT / "Chars/rogue/portrait_0.png"), (190, 150, 240)), (40, 30, 60)),
        "Voltereta": (framed((912, 1055, 1045, 1188)), (150, 110, 70)),
        "LluviaFlechas": (arrows(), (150, 120, 70)),
        "Cepo": (load(fx / "trap.png"), (120, 110, 100)),
        "CharcoPlaga": (load(fx / "poison_cloud.png"), (70, 150, 60)),
        "Maldicion": (load(wp / "calavera_plaga.png"), (110, 60, 140)),
        "DrenarVida": (framed((330, 1375, 460, 1470)), (150, 40, 70)),
        "LuzSanadora": (load(fx / "heal.png"), (80, 170, 90)),
        "Destello": (tinted(load(fx / "rune.png"), (255, 250, 200)), (210, 190, 110)),
        "Egida": (load(fx / "aegis.png"), (210, 180, 80)),
        "Granada": (framed((512, 1055, 645, 1188)), (200, 100, 40)),
        "Sobrecarga": (rot(tinted(load(fx / "bolt.png"), (140, 220, 255))), (60, 150, 220)),
        "Torreta": (load(fx / "turret.png"), (150, 120, 80)),
    }
    # Habilidades nuevas de la sección 10 de docs/CLASES.md y las dos esquivas.
    pal = {"O": (26, 20, 34), "R": (222, 70, 70), "E": (255, 214, 92), "n": (200, 70, 40)}
    imp_rows = ["..O....O..", ".ORO..ORO.", ".ORRRRRRO.", "ORRERRERRO", "ORRRRRRRRO",
                ".ORRnnRRO.", "..ORRRRO..", ".ORO..ORO.", ".OO....OO."]
    imp = Image.new("RGBA", (10, len(imp_rows)))
    for y, row in enumerate(imp_rows):
        for x, ch in enumerate(row):
            if ch in pal:
                imp.putpixel((x, y), pal[ch] + (255,))
    sword = load(wp / "espada_larga.png")

    def crossed(img, angles):
        canvas = Image.new("RGBA", (32, 32))
        for a in angles:
            r = img.rotate(a, expand=True, resample=Image.NEAREST)
            canvas.alpha_composite(r, ((32 - r.width) // 2, (32 - r.height) // 2))
        return canvas

    back = load(fx / "arrow.png").rotate(180, expand=True, resample=Image.NEAREST)
    src.update({
        "DisparoLetal": (rot(tinted(load(fx / "arrow.png"), (255, 90, 80))), (170, 40, 40)),
        "BolaFuego": (load(fx / "fireball.png"), (200, 80, 30)),
        "Congelacion": (tinted(load(fx / "shard.png"), (170, 230, 255)), (60, 130, 200)),
        "Diablillos": (imp, (150, 40, 40)),
        "Iaido": (rot(tinted(sword, (240, 240, 255))), (150, 40, 50)),
        "Parada": (crossed(tinted(sword, (230, 230, 240)), (45, -45)), (120, 110, 140)),
        "TormentaAcero": (crossed(tinted(sword, (255, 200, 190)), (0, 60, 120)), (160, 50, 50)),
        "MartilloSagrado": (rot(load(wp / "martillo_ocaso.png")), (220, 180, 70)),
        "Rodar": (framed((912, 1055, 1045, 1188)), (110, 140, 90)),
        "SaltoAtras": (tinted(back, (255, 255, 255)), (90, 110, 150)),
    })
    # Las 5 clases de la sección 11 de docs/CLASES.md.
    if (fx / "skeleton.png").exists():
        src.update({
            "Furia": (tinted(load(OUT / "Chars/barbarian/portrait_0.png"), (255, 120, 90)), (170, 40, 30)),
            "Torbellino": (crossed(load(wp / "hacha_lenador.png"), (0, 120, 240)), (150, 90, 60)),
            "SaltoBrutal": (rot(load(wp / "gran_hacha.png")), (170, 90, 40)),
            "RafagaPunos": (crossed(load(wp / "vendas.png"), (0, 40, -40)), (200, 120, 40)),
            "PalmaChi": (load(fx / "chi_fist.png"), (110, 160, 220)),
            "PasoViento": (tinted(back, (200, 240, 255)), (80, 150, 170)),
            "AlzarMuertos": (load(fx / "skeleton.png"), (60, 130, 70)),
            "InvocarEsqueleto": (load(OUT / "Chars/necromancer/portrait_0.png"), (50, 120, 60)),
            "ExplosionCadaver": (tinted(load(fx / "skeleton.png"), (255, 160, 90)), (170, 70, 40)),
            "TotemCuracion": (load(fx / "totem_heal.png"), (70, 160, 80)),
            "TotemRayos": (load(fx / "totem_bolt.png"), (70, 120, 200)),
            "CadenaRayos": (rot(tinted(load(fx / "bolt.png"), (170, 220, 255))), (50, 90, 180)),
            "FormaOso": (load(OUT / "Chars/druid/bear_idle_0.png"), (120, 80, 40)),
            "Rejuvenecer": (load(fx / "heal.png"), (60, 170, 80)),
            "Raices": (load(wp / "baston_roble.png"), (80, 130, 50)),
        })
    for name, (img, color) in src.items():
        bbox = img.getbbox()
        if bbox:
            img = img.crop(bbox)
        k = min(14 / img.width, 14 / img.height)
        if k < 1:
            img = img.resize((max(1, round(img.width * k)), max(1, round(img.height * k))), Image.NEAREST)
        elif k >= 2:
            img = img.resize((img.width * int(k), img.height * int(k)), Image.NEAREST)
        canvas = Image.new("RGBA", (16, 16), tuple(int(c * 0.35) for c in color) + (230,))
        canvas.alpha_composite(img, ((16 - img.width) // 2, (16 - img.height) // 2))
        canvas.resize((48, 48), Image.NEAREST).save(UI_OUT / f"skill_{name}.png")
    print(f"  iconos: {len(src)}")


UI_OUT = ROOT / "Assets/_Game/Resources/UI"


def ui_kit():
    """Piezas de interfaz de ui.png para el HUD y el menú (IMGUI). Se guardan x3 en Resources/UI:
    los bordes de 9 trozos de GUIStyle se dibujan a 1 píxel de textura por píxel de pantalla."""
    sprites("ui", {
        "panel": ((80, 80, 660, 670), 48),
        "bar_frame": ((736, 80, 1436, 196), 64),
        "skill_shield": ((1530, 90, 1730, 300), 16),
        "skill_blink": ((1760, 90, 1960, 300), 16),
        "rune": ((1550, 500, 1670, 680), 12),
        "forge": ((1750, 500, 1970, 680), 16),
        "lock": ((1530, 860, 1660, 1024), 8),
        "slot": ((120, 820, 370, 1060), 20),
        "slot_on": ((450, 820, 700, 1070), 20),
        "badge_blue": ((150, 1230, 340, 1450), 12),
        "badge_red": ((500, 1230, 690, 1450), 12),
        "logo": ((110, 1580, 1950, 1920), 160),
    }, folder=UI_OUT, scale=3)
    # El marco de barra trae un poco de relleno turquesa: el interior pasa a fondo oscuro.
    frame = np.array(Image.open(UI_OUT / "bar_frame.png").convert("RGBA"))
    frame[6:-6, 6:-6] = (20, 16, 28, 255)
    Image.fromarray(frame).save(UI_OUT / "bar_frame.png")
    # Relleno de barra: el interior de la barra azul en grises, para teñirlo desde el código.
    a = load_rgba(RAW / "ui.png")
    img = downsample_mode(a, np.ones(a.shape[:2], dtype=bool), (760, 600, 1420, 668), 60, 4, 0.0)
    arr = np.array(img).astype(np.float32)
    lum = arr[..., :3].mean(axis=2)
    lum = lum / max(1.0, lum.max())
    arr[..., :3] = (lum[..., None] * 255).clip(0, 255)
    img = Image.fromarray(arr.astype(np.uint8)).resize((60 * 3, 4 * 3), Image.NEAREST)
    img.save(UI_OUT / "bar_fill.png")


def buttons():
    """Botones de 9 trozos para IMGUI (16x12 píxeles de arte, x3): piedra con brillo arriba y labio abajo.
    Estados: normal, encima, pulsado, activo (dorado) y principal (turquesa)."""
    outline = (20, 16, 28)
    looks = {
        "btn": ((78, 68, 102), (54, 46, 74), (118, 106, 150)),
        "btn_hover": ((98, 86, 128), (70, 60, 94), (150, 136, 190)),
        "btn_on": ((112, 84, 46), (80, 58, 30), (226, 186, 96)),
        "btn_on_hover": ((132, 100, 56), (96, 70, 38), (246, 210, 120)),
        "btn_primary": ((36, 118, 108), (24, 84, 78), (120, 236, 216)),
        "btn_primary_hover": ((48, 140, 128), (32, 102, 94), (160, 250, 232)),
    }
    for name, (top, bottom, light) in looks.items():
        for pressed in (False, True):
            w, h = 16, 12
            a = np.zeros((h, w, 4), dtype=np.uint8)
            lip = 0 if pressed else 2
            y0 = 1 if pressed else 0
            for y in range(y0, h):
                for x in range(w):
                    corner = (x in (0, w - 1)) and (y in (y0, h - 1))
                    if corner:
                        continue
                    if x in (0, w - 1) or y in (y0, h - 1):
                        a[y, x] = outline + (255,)
                    elif y >= h - 1 - lip:
                        a[y, x] = tuple(int(c * 0.45) for c in bottom) + (255,)
                    elif y == y0 + 1:
                        a[y, x] = light + (255,)
                    else:
                        t = (y - y0 - 2) / max(1, h - lip - y0 - 4)
                        a[y, x] = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(3)) + (255,)
            img = Image.fromarray(a).resize((w * 3, h * 3), Image.NEAREST)
            img.save(UI_OUT / f"{name}{'_down' if pressed else ''}.png")
    print("  botones")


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

def weapons_f7():
    """Armas de las 6 clases de F7. Recortes medidos sobre las hojas de 2048x2048."""
    weapons("paladin_weapons", {"martillo_hierro": 18, "martillo_guerra": 20, "maza_bendita": 20, "martillo_ocaso": 22},
            crops=[(80, 170, 750, 505), (1020, 70, 1795, 585), (85, 850, 830, 1140), (1030, 950, 1840, 1225)],
            erase=[(745, 850, 1010, 935), (1060, 840, 1460, 960)], grid_lines=True)
    weapons("rogue_weapons", {"dagas_gemelas": 12, "dagas_venenosas": 12, "hojas_curvas": 16, "colmillos_medianoche": 16},
            crops=[(110, 100, 925, 340), (1130, 100, 1940, 340), (80, 1080, 945, 1430), (1100, 1080, 1975, 1420)])
    weapons("huntress_weapons", {"arco_corto": 20, "ballesta": 18, "arco_largo": 26, "arco_halcon": 26},
            crops=[(390, 50, 655, 770), (1070, 115, 2015, 635), (170, 880, 865, 1990), (1125, 865, 1900, 1940)],
            rotate={"arco_largo": 30, "arco_halcon": 33}, cover=0.12)
    weapons("witch_weapons", {"varita_maldita": 14, "cetro_sombras": 18, "calavera_plaga": 12, "grimorio_vacio": 12},
            crops=[(100, 110, 935, 935), (1100, 120, 1930, 945), (220, 1090, 865, 1980), (1110, 1200, 1980, 1900)],
            rotate={"varita_maldita": -45, "cetro_sombras": -45})
    weapons("priest_weapons", {"cetro_luz": 18, "baculo_plata": 20, "incensario": 14, "reliquia_alba": 12},
            crops=[(100, 110, 925, 945), (1100, 130, 1920, 945), (300, 1100, 730, 1940), (1100, 1175, 1960, 1920)],
            rotate={"cetro_luz": -45, "baculo_plata": -45})
    weapons("engineer_weapons", {"pistola": 13, "escopeta": 20, "subfusil": 15, "canon_rebote": 18},
            crops=[(140, 280, 900, 780), (1060, 380, 1995, 650), (130, 1275, 895, 1775), (1070, 1280, 2005, 1765)],
            erase=[(100, 560, 470, 940), (1580, 130, 1920, 395), (1100, 620, 1440, 660)],
            flip=("pistola", "escopeta", "subfusil"))


def samurai_f9():
    """Armas del Samurái, diablillo y bola de fuego (samurai_weapons.png, 2048x2048, con cuadrícula)."""
    weapons("samurai_weapons", {"katana": 24, "nodachi": 28, "katanas_gemelas": 18, "filo_crepusculo": 28},
            crops=[(106, 138, 960, 262), (106, 440, 1272, 632), (1452, 122, 1823, 456), (784, 784, 1765, 914)],
            grid_lines=True, flip=("filo_crepusculo",), cover=0.15)
    sprites("samurai_weapons", {
        "imp": ((143, 1070, 345, 1267), 16),
        "fireball": ((1044, 1468, 1277, 1585), 14),
    }, cover=0.25)


# ---------- Hojas de F10 (fondo y cuadrícula variables) ----------

def clean_background(a: np.ndarray, tolerance: int = 38, line_run: int = 200) -> np.ndarray:
    """Fondo = el color más repetido de la hoja (magenta, magenta apagado o gris). Lo pasa a magenta puro
    y devuelve la máscara de dibujo sin las líneas largas de la cuadrícula."""
    q = (a[..., :3] // 8).reshape(-1, 3)
    keys = q[:, 0] * 1024 + q[:, 1] * 32 + q[:, 2]
    vals, counts = np.unique(keys[::7], return_counts=True)
    k = vals[counts.argmax()]
    bgc = np.array([k // 1024, (k // 32) % 32, k % 32]) * 8 + 4
    bg = (np.abs(a[..., :3] - bgc).max(axis=2) < tolerance) | magenta_mask(a)
    a[bg] = (255, 0, 255, 255)
    opaque = ~bg
    clean_background.plain = opaque.copy()
    lum = a[..., :3].mean(axis=2)
    # Línea de cuadrícula: racha oscura de más de 200 píxeles. Se borra con 3 píxeles a cada lado
    # para llevarse el borde suavizado.
    dark = opaque & (lum < 110)
    line = dark & ~remove_grid_lines(dark, dark, min_run=line_run)
    grow = line.copy()
    for d in range(1, 4):
        grow[d:] |= line[:-d]; grow[:-d] |= line[d:]
        grow[:, d:] |= line[:, :-d]; grow[:, :-d] |= line[:, d:]
    opaque &= ~grow
    return opaque


def character_boxes(name: str, rows: list[tuple[str, tuple[int, int, int, int], int]], body_height: int = 24,
                    portrait_box: tuple[int, int, int, int] | None = None, extra_height: dict[str, int] | None = None,
                    tolerance: int = 38, sheet: str | None = None, line_run: int = 200):
    """Hoja de personaje con una caja por fila (x0, y0, x1, y1) y el número de fotogramas esperado.
    Dentro de cada caja los fotogramas se separan por columnas vacías.
    Las filas cuyo nombre empieza igual que una clave de extra_height (forma de oso) llevan su propia escala
    y su propio lienzo."""
    extra_height = extra_height or {}
    a = load_rgba(RAW / f"{sheet or name + '_sheet'}.png")
    opaque = clean_background(a, tolerance, line_run)
    found = {}
    for anim, (x0, y0, x1, y1), expected in rows:
        sub = opaque[y0:y1, x0:x1]
        segs = bands(sub.any(axis=0), min_gap=18, min_size=6)
        while len(segs) > expected:
            k = min(range(len(segs)), key=lambda t: segs[t][1] - segs[t][0])
            left = segs[k][0] - segs[k - 1][1] if k > 0 else 10 ** 9
            right = segs[k + 1][0] - segs[k][1] if k + 1 < len(segs) else 10 ** 9
            j = k - 1 if left <= right else k + 1
            lo, hi = sorted((k, j))
            segs[lo] = [segs[lo][0], segs[hi][1]]
            segs.pop(hi)
        boxes = []
        for sx0, sx1 in segs:
            ys = np.nonzero(sub[:, sx0:sx1].any(axis=1))[0]
            boxes.append((x0 + sx0, y0 + ys[0], x0 + sx1, y0 + ys[-1] + 1))
        found[anim] = boxes
    def scale_for(anim):
        for prefix, h in extra_height.items():
            if anim.startswith(prefix):
                return np.median([b[3] - b[1] for b in found[prefix + "_idle"]]) / h, prefix
        return np.median([b[3] - b[1] for b in found["idle"]]) / body_height, ""
    frames = {}
    for anim, boxes in found.items():
        size, _ = scale_for(anim)
        frames[anim] = [fix_magenta_fringe(remove_specks(downsample(a, opaque, b, size))) for b in boxes]
    print(f"{name}: " + ", ".join(f"{k}={len(v)}" for k, v in frames.items()))
    folder = OUT / "Chars" / name
    folder.mkdir(parents=True, exist_ok=True)
    for old in folder.glob("*.png"):
        old.unlink()
    groups = {}
    for anim in frames:
        groups.setdefault(scale_for(anim)[1], []).append(anim)
    for _, anims in groups.items():
        body = [f for k in anims for f in frames[k]]
        cw = max(f.width for f in body) + 2
        ch = max(f.height for f in body) + 2
        cw += cw % 2
        for anim in anims:
            for i, f in enumerate(place_on_canvas(frames[anim], cw, ch, baseline=1)):
                f.save(folder / f"{anim}_{i}.png")
        print(f"  lienzo {cw}x{ch} para {anims}")
    if portrait_box:
        # El retrato es oscuro y lleva marco: sin borrar líneas, solo se recorta 14 píxeles hacia dentro.
        x0, y0, x1, y1 = portrait_box
        x0, y0, x1, y1 = x0 + 14, y0 + 14, x1 - 14, y1 - 14
        opaque = clean_background.plain
        sub = opaque[y0:y1, x0:x1]
        ys, xs = np.nonzero(sub)
        b = (x0 + xs.min(), y0 + ys.min(), x0 + xs.max() + 1, y0 + ys.max() + 1)
        psize = max(b[2] - b[0], b[3] - b[1]) / 32
        p = fix_magenta_fringe(remove_specks(downsample(a, opaque, b, psize)))
        p.save(folder / "portrait_0.png")
        frames["portrait"] = [p]
    if DEBUG:
        preview(name, frames)


def chars_f10():
    """Samurái ligero y las clases nuevas. Cajas medidas sobre cada hoja (píxeles originales)."""
    character_boxes("samurai", [
        ("idle", (85, 5, 1314, 403), 4), ("walk", (85, 406, 1966, 758), 6),
        ("hurt", (85, 761, 737, 1143), 2), ("death", (85, 1145, 1966, 1534), 5),
    ], portrait_box=(816, 1569, 1230, 2048), tolerance=16)
    character_boxes("barbarian", [
        ("idle", (0, 0, 1410, 230), 5), ("walk", (0, 233, 1891, 470), 7),
        ("hurt", (0, 473, 481, 694), 2), ("death", (0, 696, 2816, 913), 6),
        ("roll", (0, 916, 2816, 1142), 6),
    ], portrait_box=(1219, 1153, 1598, 1525))
    character_boxes("monk", [
        ("idle", (0, 0, 1219, 328), 4), ("walk", (1405, 0, 2816, 328), 5),
        ("hurt", (0, 331, 618, 637), 2), ("death", (306, 639, 2219, 927), 7),
        ("roll", (596, 929, 2219, 1146), 6),
    ], portrait_box=(1222, 1156, 1594, 1525))
    character_boxes("necromancer", [
        ("idle", (0, 0, 1049, 246), 4), ("walk", (0, 249, 2186, 497), 8),
        ("hurt", (0, 501, 530, 743), 2), ("death", (268, 747, 2816, 989), 5),
        ("roll", (268, 992, 2333, 1229), 5),
    ], portrait_box=(1251, 1230, 1565, 1530), line_run=230)
    character_boxes("druid", [
        ("idle", (33, 44, 689, 322), 3), ("walk", (995, 44, 2131, 322), 5),
        ("hurt", (33, 366, 580, 640), 2), ("death", (798, 497, 2208, 722), 5),
        ("roll", (754, 765, 2022, 973), 5),
        ("bear_idle", (22, 1333, 722, 1476), 4), ("bear_walk", (710, 1333, 1563, 1476), 5),
    ], portrait_box=(1284, 1011, 1530, 1251), extra_height={"bear": 22}, line_run=300)


def dodge_strips(sheet: str, rows: list[tuple[str, tuple[int, int, int, int], int]], body_height: int = 24):
    """Hoja con la voltereta o el salto de varias clases, una fila por clase.
    El primer fotograma de cada fila es la pose de reposo: su alto fija la escala (24 píxeles de cuerpo).
    Escribe Chars/<clase>/roll_<i>.png en el lienzo de idle_0 sin tocar el resto de fotogramas."""
    a = load_rgba(RAW / f"{sheet}.png")
    opaque = clean_background(a)
    for cls, (x0, y0, x1, y1), expected in rows:
        sub = opaque[y0:y1, x0:x1]
        segs = bands(sub.any(axis=0), min_gap=18, min_size=6)
        while len(segs) > expected:
            k = min(range(len(segs)), key=lambda t: segs[t][1] - segs[t][0])
            left = segs[k][0] - segs[k - 1][1] if k > 0 else 10 ** 9
            right = segs[k + 1][0] - segs[k][1] if k + 1 < len(segs) else 10 ** 9
            j = k - 1 if left <= right else k + 1
            lo, hi = sorted((k, j))
            segs[lo] = [segs[lo][0], segs[hi][1]]
            segs.pop(hi)
        boxes = []
        for sx0, sx1 in segs:
            ys = np.nonzero(sub[:, sx0:sx1].any(axis=1))[0]
            boxes.append((x0 + sx0, y0 + ys[0], x0 + sx1, y0 + ys[-1] + 1))
        size = (boxes[0][3] - boxes[0][1]) / body_height
        frames = [fix_magenta_fringe(remove_specks(downsample(a, opaque, b, size))) for b in boxes]
        folder = OUT / "Chars" / cls
        cw, ch = Image.open(folder / "idle_0.png").size
        cw = max(cw, max(f.width for f in frames) + 2)
        ch = max(ch, max(f.height for f in frames) + 2)
        cw += cw % 2
        for old in folder.glob("roll_*.png"):
            old.unlink()
        for i, f in enumerate(place_on_canvas(frames, cw, ch, baseline=1)):
            f.save(folder / f"roll_{i}.png")
        print(f"{sheet} {cls}: {len(frames)} fotogramas, lienzo {cw}x{ch}")


def arcane_orb():
    """Orbe arcano del Mago: es morado y magenta_mask lo borraba entero (tono rosado con poco verde).
    Aquí solo es fondo el magenta puro."""
    a = load_rgba(RAW / "effects.png")
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mask = ~((r > 200) & (b > 200) & (g < 90)) & (a[..., :3].max(axis=2) > 40)
    box = (330, 34, 490, 190)
    sub = mask[box[1]:box[3], box[0]:box[2]]
    ys, xs = np.nonzero(sub)
    tight = (box[0] + xs.min(), box[1] + ys.min(), box[0] + xs.max() + 1, box[1] + ys.max() + 1)
    img = downsample_mode(a, mask, tight, 8, 8, cover=0.4)
    img.save(OUT / "Fx" / "arcane_orb.png")
    print("arcane_orb", img.size, int((np.array(img)[..., 3] > 0).sum()), "px")


def app_icon():
    """Icono del .exe (prompt 42): app_icon.png recortado al cuadrado central y bajado a 256x256.
    Si el dibujo trae fondo magenta, ese fondo pasa a transparente."""
    src = RAW / "app_icon.png"
    if not src.exists():
        return
    img = Image.open(src).convert("RGBA")
    side = min(img.size)
    left, top = (img.width - side) // 2, (img.height - side) // 2
    img = img.crop((left, top, left + side, top + side))
    a = np.array(img)
    r, g, b = a[..., 0].astype(int), a[..., 1].astype(int), a[..., 2].astype(int)
    a[(r > 200) & (b > 200) & (g < 90), 3] = 0
    # El emblema llena el icono: recorte cuadrado a su caja con un 3% de margen.
    ys, xs = np.nonzero(a[..., 3] > 0)
    cx, cy = (xs.min() + xs.max()) // 2, (ys.min() + ys.max()) // 2
    half = int(max(xs.max() - xs.min(), ys.max() - ys.min()) * 0.53)
    pad = np.zeros((a.shape[0] + 2 * half, a.shape[1] + 2 * half, 4), np.uint8)
    pad[half:half + a.shape[0], half:half + a.shape[1]] = a
    a = pad[cy:cy + 2 * half, cx:cx + 2 * half]
    out = OUT / "UI"
    out.mkdir(parents=True, exist_ok=True)
    Image.fromarray(a).resize((256, 256), Image.LANCZOS).save(out / "app_icon.png")
    print("app_icon: 256x256")


def vfx_sheets():
    """Efectos de los prompts 40 y 41. Cada fotograma viene en una celda gris sobre magenta.
    Es fondo el magenta y el gris poco saturado de las celdas (con sus ladrillos); se queda el blanco,
    el contorno oscuro y todo lo que tiene color. Las celdas vacías se saltan.
    Todos los fotogramas de una fila comparten escala: el mayor mide "size" píxeles.
    Salen en Art/Fx/Anim/vfx_<nombre>_<i>.png."""
    sheets = {
        "vfx_attack": [("slash", 28), ("whirlwind", 32), ("slam", 32), ("holy", 36),
                       ("frost", 36), ("poison", 28), ("shadow", 26), ("dash", 28)],
        "vfx_support": [("heal", 28), ("shield", 26), ("rage", 28), ("chi", 28),
                        ("roots", 28), ("warcry", 32), ("stun", 20), ("chain", 32)],
    }
    folder = OUT / "Fx" / "Anim"
    folder.mkdir(parents=True, exist_ok=True)
    for old in folder.glob("vfx_*.png"):
        old.unlink()
    for sheet, rows in sheets.items():
        a = load_rgba(RAW / f"{sheet}.png")
        r, g, b = a[..., 0], a[..., 1], a[..., 2]
        mag = (r > 180) & (b > 180) & (g < 110)
        mx = a[..., :3].max(axis=2)
        mn = a[..., :3].min(axis=2)
        lum = a[..., :3].mean(axis=2)
        grey = ((mx - mn) < 32) & (lum > 40) & (lum < 150)
        art = ~mag & ~grey
        # Filas: bandas horizontales con celdas grises.
        cell = ~mag
        row_bands = bands(cell.mean(axis=1) > 0.15, min_gap=6, min_size=60)
        assert len(row_bands) == len(rows), (sheet, len(row_bands))
        for (name, size), (y0, y1) in zip(rows, row_bands):
            cols = bands(cell[y0:y1].mean(axis=0) > 0.5, min_gap=4, min_size=40)
            boxes = []
            for x0, x1 in cols:
                sub = art[y0 + 4:y1 - 4, x0 + 4:x1 - 4]
                if sub.sum() < 400:
                    continue
                ys, xs = np.nonzero(sub)
                boxes.append((x0 + 4 + xs.min(), y0 + 4 + ys.min(), x0 + 5 + xs.max(), y0 + 5 + ys.max()))
            scale = max(max(bx[3] - bx[1], bx[2] - bx[0]) for bx in boxes) / size
            frames = []
            for bx in boxes:
                w = max(1, round((bx[2] - bx[0]) / scale))
                h = max(1, round((bx[3] - bx[1]) / scale))
                frames.append(remove_specks(downsample_mode(a, art, bx, w, h, cover=0.25)))
            cw = max(f.width for f in frames) + 2
            ch = max(f.height for f in frames) + 2
            for i, f in enumerate(frames):
                c = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
                c.paste(f, ((cw - f.width) // 2, (ch - f.height) // 2), f)
                c.save(folder / f"vfx_{name}_{i}.png")
            print(f"{sheet} {name}: {len(frames)} fotogramas, lienzo {cw}x{ch}")


def anim_fx():
    """Animaciones de effects.png (F2) que no se usaban: explosión y rayo.
    Una fila por animación (caja en píxeles originales, sin la columna del texto), fotogramas separados
    por columnas vacías. Todos los fotogramas de una fila comparten escala y lienzo: el alto del mayor
    pasa a "size" píxeles. Salen en Art/Fx/Anim/<nombre>_<i>.png."""
    a = load_rgba(RAW / "effects.png")
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    # Solo el magenta puro es fondo: el morado del teletransporte se borraba con magenta_mask.
    mask = ~((r > 200) & (b > 200) & (g < 90)) & (a[..., :3].max(axis=2) > 50)
    lum = a[..., :3].mean(axis=2)
    dark = mask & (lum < 60)
    line = dark & ~remove_grid_lines(dark, dark, min_run=150)
    mask &= ~line
    for d in range(1, 4):
        mask[d:] &= ~line[:-d]; mask[:-d] &= ~line[d:]
        mask[:, d:] &= ~line[:, :-d]; mask[:, :-d] &= ~line[:, d:]
    rows = {
        "explosion": ((510, 1028, 1975, 1205), 7, 26),
        "lightning": ((820, 228, 1560, 398), 3, 20),
    }
    folder = OUT / "Fx" / "Anim"
    folder.mkdir(parents=True, exist_ok=True)
    for old in folder.glob("*.png"):
        old.unlink()
    for name, ((x0, y0, x1, y1), expected, size) in rows.items():
        sub = mask[y0:y1, x0:x1]
        segs = bands(sub.any(axis=0), min_gap=10, min_size=4)
        while len(segs) > expected:
            k = min(range(len(segs)), key=lambda t: segs[t][1] - segs[t][0])
            j = k - 1 if k > 0 and (k + 1 >= len(segs) or segs[k][0] - segs[k - 1][1] <= segs[k + 1][0] - segs[k][1]) else k + 1
            lo, hi = sorted((k, j))
            segs[lo] = [segs[lo][0], segs[hi][1]]
            segs.pop(hi)
        boxes = []
        for sx0, sx1 in segs:
            ys = np.nonzero(sub[:, sx0:sx1].any(axis=1))[0]
            boxes.append((x0 + sx0, y0 + ys[0], x0 + sx1, y0 + ys[-1] + 1))
        scale = max(max(bx[3] - bx[1], bx[2] - bx[0]) for bx in boxes) / size
        frames = []
        for bx in boxes:
            w = max(1, round((bx[2] - bx[0]) / scale))
            h = max(1, round((bx[3] - bx[1]) / scale))
            f = np.array(remove_specks(downsample_mode(a, mask, bx, w, h, cover=0.3)))
            # Restos de la cuadrícula: columnas sueltas de 1 píxel de ancho.
            op = f[..., 3] > 0
            cols = op.any(axis=0)
            for x in range(f.shape[1]):
                left = x > 0 and cols[x - 1]
                right = x + 1 < f.shape[1] and cols[x + 1]
                if cols[x] and not left and not right:
                    f[:, x] = 0
            frames.append(Image.fromarray(f))
        cw = max(f.width for f in frames) + 2
        ch = max(f.height for f in frames) + 2
        for i, f in enumerate(frames):
            c = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
            c.paste(f, ((cw - f.width) // 2, (ch - f.height) // 2), f)
            c.save(folder / f"{name}_{i}.png")
        print(f"anim {name}: {len(frames)} fotogramas, lienzo {cw}x{ch}")


def short_katana():
    """Katana corta para las katanas gemelas: una en cada mano."""
    src = Image.open(OUT / "Weapons" / "katana.png")
    a = np.array(src)
    w = a.shape[1]
    cut0, cut1 = w // 2 - 1, w // 2 + 5
    b = np.concatenate([a[:, :cut0], a[:, cut1:]], axis=1)
    Image.fromarray(b).save(OUT / "Weapons" / "katana_corta.png")
    print("katana_corta", b.shape[1], "x", b.shape[0])


def chars_f11():
    """Voltereta y salto de las 8 clases antiguas, y hojas de la Chamana y la Sacerdotisa (prompts 37 a 39)."""
    dodge_strips("rolls_melee", [
        ("knight", (0, 0, 1536, 245), 6), ("paladin", (0, 250, 1536, 475), 6),
        ("rogue", (0, 480, 1536, 720), 6), ("samurai", (0, 725, 1536, 1024), 6),
    ])
    dodge_strips("jumps_ranged", [
        ("mage", (0, 0, 1536, 255), 5), ("huntress", (0, 265, 1536, 495), 5),
        ("witch", (0, 500, 1536, 752), 5), ("engineer", (0, 760, 1536, 1024), 5),
    ])
    character_boxes("shaman", [
        ("idle", (0, 5, 1024, 137), 4), ("walk", (0, 140, 1024, 272), 6),
        ("hurt", (0, 275, 1024, 402), 2), ("death", (0, 405, 780, 537), 5),
        ("roll", (0, 540, 1024, 667), 6),
    ], portrait_box=(15, 668, 205, 840), sheet="shaman_priest_sheet")
    character_boxes("priest", [
        ("idle", (0, 850, 1024, 976), 4), ("walk", (0, 978, 1024, 1101), 6),
        ("hurt", (0, 1103, 1024, 1212), 2), ("death", (0, 1214, 780, 1331), 5),
        ("roll", (195, 1335, 1024, 1462), 5),
    ], portrait_box=(15, 1325, 195, 1520), sheet="shaman_priest_sheet")


def weapons_f10():
    """Armas y objetos de las 5 clases nuevas (hojas de 2816x1536)."""
    weapons("barbarian_weapons", {"hacha_lenador": 16, "gran_hacha": 24, "hachas_arrojadizas": 12, "rompecraneos": 26},
            crops=[(55, 33, 683, 366), (33, 448, 1361, 1027), (995, 1235, 1350, 1405), (1443, 459, 2771, 1017)],
            flip=("hacha_lenador", "gran_hacha", "rompecraneos"))
    weapons("monk_weapons", {"vendas": 9, "punos_hierro": 10, "garras_tigre": 14, "punos_dragon": 11},
            crops=[(55, 82, 399, 290), (55, 443, 410, 705), (984, 503, 1623, 765), (984, 771, 1383, 1044)])
    weapons("necromancer_weapons", {"varita_hueso": 14, "baston_calaveras": 22, "libro_almas": 10, "guadana_vacio": 24},
            crops=[(44, 120, 661, 219), (44, 443, 1017, 634), (1443, 33, 1793, 344), (1454, 399, 2268, 743)])
    weapons("shaman_weapons", {"baston_plumas": 20, "tambor_ritual": 10, "lanza_trueno": 26, "cetro_espiritus": 22},
            crops=[(71, 60, 1159, 470), (98, 563, 492, 940), (1443, 71, 2711, 317), (60, 1120, 1361, 1339)])
    weapons("druid_weapons", {"baston_roble": 20, "hoz_luna": 12, "semillas_espino": 9, "baston_bosque": 26},
            crops=[(71, 44, 1246, 355), (82, 508, 727, 956), (1486, 44, 1776, 383), (984, 525, 2612, 945)])
    # Libro y puños de hierro son oscuros: el borrado de columnas de cuadrícula de weapons() se los come.
    sprites("necromancer_weapons", {"libro_almas": ((1443, 33, 1793, 344), 11)}, folder=OUT / "Weapons")
    sprites("monk_weapons", {"punos_hierro": ((55, 443, 410, 705), 10)}, folder=OUT / "Weapons")
    sprites("barbarian_weapons", {"axe_spin": ((175, 1131, 328, 1487), 12)})
    sprites("monk_weapons", {"chi_fist": ((1497, 1191, 1820, 1454), 10)}, cover=0.25)
    sprites("necromancer_weapons", {"skeleton": ((1038, 782, 1361, 1142), 16), "soul_bolt": ((1006, 1279, 1301, 1399), 10)}, cover=0.25)
    sprites("shaman_weapons", {"totem_heal": ((1858, 552, 2252, 984), 16), "totem_bolt": ((1864, 1082, 2246, 1487), 16)}, cover=0.25)
    sprites("druid_weapons", {"thorn": ((978, 1208, 1339, 1350), 9)}, cover=0.25)


if __name__ == "__main__":
    character("knight", ANIMS)
    character("mage", ANIMS)
    # Las hojas de F7 traen cuadrícula oscura entre fotogramas.
    for cls in ("paladin", "rogue", "huntress", "witch", "engineer", "priest"):
        if (RAW / f"{cls}_sheet.png").exists():
            character(cls, ANIMS, grid_lines=True)
    weapons("knight_weapons", {"espada_larga": 20, "mandoble": 24, "hacha_guerra": 18, "juramento_alba": 24}, pink=False)
    # La hoja del mago trae cuadrícula, un caballero tumbado bajo el bastón de meteoros y una nube suelta:
    # cada arma se recorta a mano y se borran los restos.
    weapons("mage_weapons", {"baston_arcano": 30, "baston_escarcha": 30, "varita_rayo": 18, "baston_meteoros": 32},
            crops=[(130, 100, 1265, 312), (130, 480, 1265, 700), (130, 840, 870, 1050), (130, 1195, 1600, 1550)],
            erase=[(455, 1428, 790, 1530)], pink=False)
    weapons_f7()
    fx_f7()
    samurai_f9()
    chars_f10()
    chars_f11()
    short_katana()
    arcane_orb()
    anim_fx()
    vfx_sheets()
    app_icon()
    weapons_f10()
    tiles_maps()
    ui_kit()
    decor()
    skill_icons()
    buttons()
