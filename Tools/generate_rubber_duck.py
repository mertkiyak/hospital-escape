"""Low poly sarı lastik oyuncak ördek -> Assets/Models/LowPolyRubberDuck.obj (+ .mtl).

Elle düzenleme; bu script'i değiştirip yeniden çalıştır:  python Tools/generate_rubber_duck.py

Ölçü: ~0.076 x 0.10 x 0.11 m (G x Y x D), pivot zeminde gövdenin ortası, gaga +Z (Unity'de de +Z).
Gövde düz tabanlı (masaya oturur), kuyruk yukarı kalkık.
Gruplar: Govde (gövde, baş, kanatlar), Gaga, Gozler.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

MATERIALS = {  # ad: (renk sRGB, parlaklık, Ns) — lastik: biraz parlak
    "Ordek_Sari":     ((1.00, 0.84, 0.10), 0.35, 60),
    "Ordek_SariKoyu": ((0.96, 0.72, 0.05), 0.30, 60),
    "Ordek_Turuncu":  ((1.00, 0.48, 0.08), 0.35, 60),
    "Ordek_Siyah":    ((0.04, 0.04, 0.05), 0.60, 120),
    "Ordek_Beyaz":    ((0.97, 0.97, 0.95), 0.40, 80),
}


def surface(mtl, f, center, nlat=8, nlon=14):
    """f(u, v) -> nokta; u 0 (alt kutup) .. 1 (üst kutup), v 0..1 boylam. Yumuşak normaller sonlu farkla."""
    e = 1e-4

    def normal(u, v):
        u = min(max(u, 2 * e), 1 - 2 * e)
        du = sub(f(u + e, v), f(u - e, v))
        dv = sub(f(u, v + e), f(u, v - e))
        n = norm(cross(dv, du))
        if dot(n, sub(f(u, v), center)) < 0:
            n = mul(n, -1)
        return n

    grid = [[(f(i / nlat, j / nlon), normal(i / nlat, j / nlon)) for j in range(nlon)] for i in range(nlat + 1)]
    for i in range(nlat):
        for j in range(nlon):
            k = (j + 1) % nlon
            a, b, c, d = grid[i][j], grid[i][k], grid[i + 1][k], grid[i + 1][j]
            if i == 0:          # alt kutup: tek nokta, üçgen
                q = [a, c, d]
            elif i == nlat - 1:  # üst kutup
                q = [a, b, c]
            else:
                q = [a, b, c, d]
            hint = mul(add(add(q[0][1], q[1][1]), q[2][1]), 1.0)
            smooth_poly(mtl, [p for p, _ in q], [n for _, n in q], hint)


def ellipsoid_fn(c, r):
    def f(u, v):
        th = math.pi * (u - 0.5)
        ph = 2 * math.pi * v
        return (c[0] + r[0] * math.cos(th) * math.sin(ph),
                c[1] + r[1] * math.sin(th),
                c[2] + r[2] * math.cos(th) * math.cos(ph))
    return f


def ellipsoid(mtl, c, r, nlat=8, nlon=14):
    surface(mtl, ellipsoid_fn(c, r), c, nlat, nlon)


# --- gövde: elipsoid, tabanı düzlenmiş, arkası kuyruğa doğru kalkık ---
BODY_C, BODY_R = (0.0, 0.032, 0.0), (0.038, 0.030, 0.050)
FLOOR = 0.0


def body(u, v):
    x, y, z = ellipsoid_fn(BODY_C, BODY_R)(u, v)
    # kuyruk: arka üst kısım yukarı ve biraz geriye çekilir, ucu sivrilir
    back = max(0.0, (-z - 0.015) / 0.035)          # 0 ortada .. 1 en arkada
    upper = max(0.0, (y - 0.020) / 0.042)          # alt yarı az etkilenir
    lift = back * back * upper
    y += 0.046 * lift
    z -= 0.012 * lift
    x *= 1.0 - 0.45 * back * back                   # kuyruk daralır
    y = max(y, FLOOR)                               # düz taban
    return (x, y, z)


group("Govde")
surface("Ordek_Sari", body, BODY_C, nlat=10, nlon=16)

# baş
HEAD_C, HEAD_R = (0.0, 0.076, 0.024), 0.026
ellipsoid("Ordek_Sari", HEAD_C, (HEAD_R, HEAD_R * 0.97, HEAD_R), nlat=8, nlon=14)

# kanatlar: yanlarda yassı, hafif geriye ve yukarı eğik
for s in (-1, 1):
    m = mark()
    ellipsoid("Ordek_SariKoyu", (0, 0, 0), (0.007, 0.015, 0.025), nlat=6, nlon=10)
    M = rot_x(-14)                                   # arka ucu yukarı
    M = (mat_apply(rot_y(s * 8), M[0]), mat_apply(rot_y(s * 8), M[1]), mat_apply(rot_y(s * 8), M[2]))
    transform(m, M, (s * 0.034, 0.038, -0.008))

# --- gaga: üst ve alt çene, ikisi de yassı elipsoid ---
group("Gaga")
ellipsoid("Ordek_Turuncu", (0.0, 0.0705, 0.048), (0.0135, 0.0050, 0.0145), nlat=6, nlon=12)
ellipsoid("Ordek_Turuncu", (0.0, 0.0655, 0.045), (0.0105, 0.0032, 0.0110), nlat=5, nlon=10)

# --- gözler: beyaz akın önünde siyah bebek ---
group("Gozler")
for s in (-1, 1):
    d = norm((s * 0.56, 0.32, 0.76))
    ellipsoid("Ordek_Beyaz", add(HEAD_C, mul(d, HEAD_R - 0.0015)), (0.0058, 0.0058, 0.0058), nlat=5, nlon=10)
    ellipsoid("Ordek_Siyah", add(HEAD_C, mul(d, HEAD_R + 0.0025)), (0.0034, 0.0034, 0.0034), nlat=5, nlon=10)

write_obj("LowPolyRubberDuck", MATERIALS, "Tools/generate_rubber_duck.py")
