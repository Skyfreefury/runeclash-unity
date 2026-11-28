"""Genera los efectos de sonido del juego (F8) por síntesis, sin muestras de terceros.
Salida: Assets/_Game/Resources/Audio/<nombre>.wav, 44,1 kHz, mono, 16 bits.
Uso: python Tools/sfx_gen.py
"""
import wave
from pathlib import Path

import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets" / "_Game" / "Resources" / "Audio"
rng = np.random.default_rng(7)


def t(seconds):
    return np.arange(int(SR * seconds)) / SR


def env(n, attack=0.005, release=None, curve=4.0):
    """Ataque lineal corto y caída exponencial."""
    x = np.arange(n) / SR
    a = np.clip(x / max(attack, 1e-4), 0, 1)
    dur = n / SR
    d = np.exp(-curve * x / dur) if release is None else np.exp(-x / release)
    return a * d


def sweep(f0, f1, seconds, shape="sine"):
    x = t(seconds)
    f = np.geomspace(f0, f1, len(x))
    phase = 2 * np.pi * np.cumsum(f) / SR
    if shape == "square":
        return np.sign(np.sin(phase))
    if shape == "saw":
        return 2 * ((phase / (2 * np.pi)) % 1) - 1
    if shape == "tri":
        return 2 * np.abs(2 * ((phase / (2 * np.pi)) % 1) - 1) - 1
    return np.sin(phase)


def noise(seconds):
    return rng.uniform(-1, 1, int(SR * seconds))


def lowpass(x, cutoff):
    """Filtro de un polo; cutoff puede ser un array (barrido)."""
    cutoff = np.broadcast_to(np.asarray(cutoff, dtype=float), x.shape)
    a = 1 - np.exp(-2 * np.pi * cutoff / SR)
    y = np.zeros_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def pluck(freq, seconds, damp=0.996):
    """Cuerda pulsada (Karplus-Strong) para el arco."""
    n = int(SR * seconds)
    period = int(SR / freq)
    buf = rng.uniform(-1, 1, period)
    out = np.zeros(n)
    for i in range(n):
        out[i] = buf[i % period]
        buf[i % period] = damp * 0.5 * (buf[i % period] + buf[(i + 1) % period])
    return out


def tone(freq, seconds, harmonics=(1.0,), decay=6.0):
    x = t(seconds)
    s = sum(a * np.sin(2 * np.pi * freq * (k + 1) * x) for k, a in enumerate(harmonics))
    return s * env(len(x), curve=decay)


def concat(*parts):
    return np.concatenate(parts)


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[: len(p)] += p
    return out


def save(name, x, gain=0.8):
    x = np.asarray(x, dtype=float)
    peak = np.max(np.abs(x)) or 1.0
    x = x / peak * gain
    # 3 ms de fundido final para que no chasquee.
    fade = min(len(x), int(SR * 0.003))
    x[-fade:] *= np.linspace(1, 0, fade)
    OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    print(f"{name}.wav {len(x) / SR:.2f} s")


def main():
    # Tajo: ruido con barrido de filtro de agudo a grave.
    n = noise(0.14)
    save("slash", highpass(lowpass(n, np.geomspace(9000, 1200, len(n))), 400) * env(len(n), 0.01, curve=5))
    # Disparo de bala: chasquido cuadrado y ruido corto.
    save("shot", mix(sweep(900, 180, 0.07, "square") * env(int(SR * 0.07), curve=7) * 0.5,
                     lowpass(noise(0.05), 5000) * env(int(SR * 0.05), curve=9)), 0.6)
    # Disparo mágico: seno que sube con vibrato.
    x = t(0.16)
    save("magic", np.sin(2 * np.pi * np.cumsum(np.geomspace(500, 1400, len(x)) * (1 + 0.03 * np.sin(2 * np.pi * 30 * x))) / SR)
         * env(len(x), 0.01, curve=4), 0.5)
    # Arco: cuerda pulsada.
    save("bow", highpass(pluck(196, 0.25, 0.99), 120) * env(int(SR * 0.25), 0.002, curve=5), 0.7)
    # Golpe recibido por un objetivo.
    save("hit", mix(sweep(220, 60, 0.09) * env(int(SR * 0.09), curve=6), lowpass(noise(0.06), 2500) * env(int(SR * 0.06), curve=8) * 0.6), 0.7)
    # Héroe propio herido.
    save("hurt", sweep(600, 180, 0.16, "square") * env(int(SR * 0.16), curve=4) * 0.6, 0.55)
    # Muerte: barrido largo hacia abajo con ruido.
    save("death", mix(sweep(520, 70, 0.55, "saw") * env(int(SR * 0.55), curve=3) * 0.5,
                      lowpass(noise(0.5), 900) * env(int(SR * 0.5), curve=4) * 0.5), 0.65)
    # Runa: dos notas brillantes.
    save("rune", concat(tone(1318, 0.07, (1, 0.3), 5), tone(1760, 0.12, (1, 0.3), 5)), 0.45)
    # Esquirla: arpegio agudo.
    save("shard", concat(tone(1568, 0.05, (1, 0.4)), tone(1976, 0.05, (1, 0.4)), tone(2349, 0.12, (1, 0.4))), 0.4)
    # Orbe: burbuja.
    save("orb", sweep(300, 900, 0.12) * env(int(SR * 0.12), 0.01, curve=3), 0.45)
    # Subida de nivel: arpegio mayor.
    save("levelup", concat(*[tone(f, 0.09 if i < 3 else 0.3, (1, 0.5, 0.25), 4) for i, f in enumerate((523, 659, 784, 1047))]), 0.5)
    # Cofre: crujido de madera y campanita.
    creak = lowpass(noise(0.2), 600) * (0.5 + 0.5 * np.sin(2 * np.pi * 35 * t(0.2))) * env(int(SR * 0.2), 0.02, curve=2)
    save("chest", concat(creak, tone(1047, 0.1, (1, 0.5)), tone(1568, 0.25, (1, 0.5))), 0.55)
    # Explosión: ruido grave con caída larga.
    n = noise(0.7)
    save("explosion", mix(lowpass(n, np.geomspace(3000, 150, len(n))) * env(len(n), 0.003, curve=4),
                          sweep(120, 35, 0.4) * env(int(SR * 0.4), curve=4) * 0.8), 0.8)
    # Habilidad: soplido con barrido.
    n = noise(0.32)
    save("skill", lowpass(n, np.concatenate([np.geomspace(400, 5000, len(n) // 2), np.geomspace(5000, 600, len(n) - len(n) // 2)]))
         * np.sin(np.linspace(0, np.pi, len(n))), 0.55)
    # Baja: campana.
    save("kill", tone(880, 0.45, (1, 0.6, 0.3, 0.2), 4) + tone(1320, 0.45, (0.5,), 5), 0.5)
    # Clic de interfaz.
    save("click", tone(2000, 0.03, (1,), 12), 0.35)
    # Desvío de bala con un tajo: ping metálico.
    save("deflect", tone(2637, 0.18, (1, 0, 0.4, 0, 0.2), 6), 0.45)
    # Aviso del cofre central: dos campanadas graves.
    save("alert", concat(tone(392, 0.35, (1, 0.5, 0.3), 3), tone(523, 0.6, (1, 0.5, 0.3), 3)), 0.6)


if __name__ == "__main__":
    main()
