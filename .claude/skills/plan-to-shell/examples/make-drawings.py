"""The two test drawings of the plan-to-shell skill, as SVG (then PNG with headless Chrome):

    python3 make-drawings.py            # writes house-a-plan.svg, house-b-sketch.svg beside this file
    "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" --headless=new --hide-scrollbars \
        --window-size=1200,1000 --screenshot=house-a-plan.png house-a-plan.svg

(a) a clean architectural plan, 12 x 9 m, dimensioned, with an identical first floor said in a note;
(b) a rough sketch with only its overall width written.
"""

from __future__ import annotations

import math
import random
from pathlib import Path

HERE = Path(__file__).parent


# ─── (a) the clean plan ──────────────────────────────────────────────────────

S = 70.0          # px per m
OX, OY = 170.0, 150.0   # where (0, 9) lands: x to the east, y to the north
W, D = 12.0, 9.0


def P(x: float, y: float) -> tuple[float, float]:
    return OX + x * S, OY + (D - y) * S


def rect(x1, y1, x2, y2, **a) -> str:
    (ax, ay), (bx, by) = P(x1, y2), P(x2, y1)
    attrs = " ".join(f'{k.replace("_", "-")}="{v}"' for k, v in a.items())
    return f'<rect x="{ax:.1f}" y="{ay:.1f}" width="{bx - ax:.1f}" height="{by - ay:.1f}" {attrs}/>'


def line(x1, y1, x2, y2, **a) -> str:
    (ax, ay), (bx, by) = P(x1, y1), P(x2, y2)
    attrs = " ".join(f'{k.replace("_", "-")}="{v}"' for k, v in a.items())
    return f'<line x1="{ax:.1f}" y1="{ay:.1f}" x2="{bx:.1f}" y2="{by:.1f}" {attrs}/>'


def text(x, y, s, size=15, anchor="middle", weight="normal", px=False, rotate=None) -> str:
    X, Y = (x, y) if px else P(x, y)
    rot = f' transform="rotate({rotate} {X:.1f} {Y:.1f})"' if rotate is not None else ""
    return f'<text x="{X:.1f}" y="{Y:.1f}" font-size="{size}" text-anchor="{anchor}" font-weight="{weight}"{rot}>{s}</text>'


def dim_h(x1, x2, y_px, label) -> str:
    """A horizontal dimension at a pixel height."""
    ax, bx = P(x1, 0)[0], P(x2, 0)[0]
    out = [f'<line x1="{ax:.1f}" y1="{y_px}" x2="{bx:.1f}" y2="{y_px}" stroke="#000" stroke-width="1"/>']
    for X in (ax, bx):
        out.append(f'<line x1="{X - 5:.1f}" y1="{y_px + 5}" x2="{X + 5:.1f}" y2="{y_px - 5}" stroke="#000" stroke-width="1.4"/>')
        out.append(f'<line x1="{X:.1f}" y1="{y_px - 9}" x2="{X:.1f}" y2="{y_px + 9}" stroke="#000" stroke-width="0.8"/>')
    out.append(text((ax + bx) / 2, y_px - 6, label, 14, px=True))
    return "\n".join(out)


def dim_v(y1, y2, x_px, label) -> str:
    ay, by = P(0, y1)[1], P(0, y2)[1]
    out = [f'<line x1="{x_px}" y1="{ay:.1f}" x2="{x_px}" y2="{by:.1f}" stroke="#000" stroke-width="1"/>']
    for Y in (ay, by):
        out.append(f'<line x1="{x_px - 5}" y1="{Y + 5:.1f}" x2="{x_px + 5}" y2="{Y - 5:.1f}" stroke="#000" stroke-width="1.4"/>')
        out.append(f'<line x1="{x_px - 9}" y1="{Y:.1f}" x2="{x_px + 9}" y2="{Y:.1f}" stroke="#000" stroke-width="0.8"/>')
    out.append(text(x_px - 7, (ay + by) / 2, label, 14, px=True, rotate=-90))
    return "\n".join(out)


def door(x, y, w, hinge, swing) -> str:
    """A door leaf and its arc: hinge at (x, y), along +x (hinge='x') or +y ('y'), swinging to +1/-1 across."""
    if hinge == "x":
        ax, ay = P(x, y)
        bx, by = P(x, y + swing * w)
        ex, ey = P(x + w, y)
    else:
        ax, ay = P(x, y)
        bx, by = P(x + swing * w, y)
        ex, ey = P(x, y + w)
    r = w * S
    return (f'<line x1="{ax:.1f}" y1="{ay:.1f}" x2="{bx:.1f}" y2="{by:.1f}" stroke="#000" stroke-width="2"/>'
            f'<path d="M {bx:.1f} {by:.1f} A {r:.1f} {r:.1f} 0 0 {1 if swing * (1 if hinge == "x" else -1) < 0 else 0} {ex:.1f} {ey:.1f}" '
            f'fill="none" stroke="#000" stroke-width="0.8"/>')


def house_a() -> str:
    o = []
    o.append(f'<rect width="1200" height="1000" fill="#fff"/>')
    o.append('<g font-family="Helvetica, Arial, sans-serif" fill="#000">')
    # axes
    for x, n in ((0, "1"), (6, "2"), (12, "3")):
        o.append(line(x, -0.9, x, D + 1.3, stroke="#c00", stroke_width=0.8, stroke_dasharray="14 4 2 4"))
        cx, cy = P(x, D + 1.6)
        o.append(f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="15" fill="#fff" stroke="#c00" stroke-width="1.2"/>')
        o.append(text(cx, cy + 5, n, 15, px=True))
    for y, n in ((0, "A"), (4.5, "B"), (9, "C")):
        o.append(line(-1.3, y, W + 0.9, y, stroke="#c00", stroke_width=0.8, stroke_dasharray="14 4 2 4"))
        cx, cy = P(-1.6, y)
        o.append(f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="15" fill="#fff" stroke="#c00" stroke-width="1.2"/>')
        o.append(text(cx, cy + 5, n, 15, px=True))
    # outer walls (0.38, centred on the axes' outline) and inner walls
    t = 0.38
    o.append(rect(-t / 2, -t / 2, W + t / 2, D + t / 2, fill="#bbb", stroke="#000", stroke_width=1.6))
    o.append(rect(t / 2, t / 2, W - t / 2, D - t / 2, fill="#fff", stroke="#000", stroke_width=1.6))
    def wall(x1, y1, x2, y2, th):
        if x1 == x2:
            o.append(rect(x1 - th / 2, y1, x1 + th / 2, y2, fill="#888", stroke="#000", stroke_width=1))
        else:
            o.append(rect(x1, y1 - th / 2, x2, y1 + th / 2, fill="#888", stroke="#000", stroke_width=1))
    # hall's north wall y = 6.00 from x 0 to 12, with door gaps; hall's south side open? no: a wall living/kitchen | hall
    wall(t / 2, 4.5, 2.4, 4.5, 0.25)          # axis B, a structural wall with the living room's opening to the hall
    wall(3.6, 4.5, 7.4, 4.5, 0.25)
    wall(8.4, 4.5, W - t / 2, 4.5, 0.25)
    wall(t / 2, 6.0, 1.0, 6.0, 0.10)
    wall(1.9, 6.0, 6.8, 6.0, 0.10)
    wall(7.7, 6.0, 8.7, 6.0, 0.10)            # the stair is open to the hall from x 8.7 to 12
    wall(6.0, 6.0, 6.0, D - t / 2, 0.25)      # axis 2: bedroom | bath
    wall(8.7, 6.0, 8.7, D - t / 2, 0.10)      # bath | stair
    # the living | kitchen boundary: open, a dashed line
    o.append(line(7.2, t / 2, 7.2, 4.375, stroke="#000", stroke_width=1, stroke_dasharray="6 5"))
    o.append(text(7.2, 2.35, "open", 12, rotate=-90))
    # doors
    o.append(door(1.0, 6.05, 0.9, "x", 1))    # bedroom
    o.append(door(6.8, 6.05, 0.9, "x", 1))    # bath
    o.append(door(2.6, 4.4, 0.9, "x", -1))    # living from the hall (double leaf drawn as one 0.90 + gap)
    o.append(door(7.45, 4.4, 0.9, "x", -1))   # kitchen from the hall
    # entrance: a gap in the east wall on the hall, y 4.8 – 5.7
    o.append(rect(W - t / 2 - 0.01, 4.8, W + t / 2 + 0.01, 5.7, fill="#fff", stroke="none"))
    o.append(door(W - t / 2, 4.8, 0.9, "y", -1))
    o.append(text(W + 0.55, 5.25, "ENTRANCE", 13, rotate=-90, weight="bold"))
    # windows: the living room's glazed wall on the south, windows elsewhere
    def window_h(x1, x2, y):
        o.append(rect(x1, y - t / 2, x2, y + t / 2, fill="#fff", stroke="#000", stroke_width=1))
        o.append(line(x1, y, x2, y, stroke="#000", stroke_width=1))
    def window_v(y1, y2, x):
        o.append(rect(x - t / 2, y1, x + t / 2, y2, fill="#fff", stroke="#000", stroke_width=1))
        o.append(line(x, y1, x, y2, stroke="#000", stroke_width=1))
    window_h(0.6, 6.9, 0.0)
    o.append(text(3.75, -0.62, "glazed wall (floor to ceiling)", 12))
    window_h(8.6, 10.6, 0.0)
    window_h(1.8, 4.2, D)
    window_h(6.9, 7.9, D)
    window_v(1.2, 3.3, 0.0)
    # the stair: a U stair in the north-east room, entered from the hall going north
    sx1, sx2, sy1, sy2 = 8.85, 11.81, 6.1, 8.81
    o.append(rect(sx1, sy1, sx2, sy2, fill="none", stroke="#000", stroke_width=1))
    mid = (sx1 + sx2) / 2
    o.append(line(mid, sy1, mid, sy2 - 0.9, stroke="#000", stroke_width=1.2))
    for i in range(8):
        y = sy1 + 0.25 * (i + 1)
        o.append(line(sx1, y, mid, y, stroke="#000", stroke_width=0.7))
        o.append(line(mid, y, sx2, y, stroke="#000", stroke_width=0.7))
    ax_, ay_ = P((sx1 + mid) / 2, sy1 + 0.1)
    bx_, by_ = P((sx1 + mid) / 2, sy2 - 0.4)
    o.append(f'<line x1="{ax_:.1f}" y1="{ay_:.1f}" x2="{bx_:.1f}" y2="{by_:.1f}" stroke="#000" stroke-width="1.4"/>')
    o.append(f'<path d="M {bx_ - 6:.1f} {by_ + 10:.1f} L {bx_:.1f} {by_:.1f} L {bx_ + 6:.1f} {by_ + 10:.1f}" fill="none" stroke="#000" stroke-width="1.4"/>')
    o.append(text((sx1 + mid) / 2 + 0.05, sy1 - 0.25, "UP", 12, weight="bold"))
    # room names and areas
    for x, y, n, a in ((3.6, 2.5, "LIVING", "32.40"), (9.6, 2.5, "KITCHEN", "21.60"), (4.0, 5.1, "HALL", "18.00"),
                       (3.0, 7.6, "BEDROOM", "18.00"), (7.35, 7.6, "BATH", "8.10"), (10.35, 8.55, "STAIR", "9.90")):
        o.append(text(x, y + 0.15, n, 16, weight="bold"))
        o.append(text(x, y - 0.25, f"{a} m²", 13))
    # dimensions
    o.append(dim_h(0, 6, 62, "6.00"))
    o.append(dim_h(6, 12, 62, "6.00"))
    o.append(dim_h(0, 12, 30, "12.00"))
    o.append(dim_h(0, 7.2, OY + D * S + 105, "7.20"))
    o.append(dim_h(7.2, 12, OY + D * S + 105, "4.80"))
    o.append(dim_h(6, 8.7, OY + D * S + 140, "2.70"))
    o.append(dim_h(8.7, 12, OY + D * S + 140, "3.30"))
    o.append(dim_v(0, 4.5, 45, "4.50"))
    o.append(dim_v(4.5, 6.0, 45, "1.50"))
    o.append(dim_v(6.0, 9.0, 45, "3.00"))
    o.append(dim_v(0, 9, 15, "9.00"))
    # north arrow, title, notes
    o.append('<g transform="translate(1100 120)"><circle r="26" fill="none" stroke="#000"/><path d="M 0 -24 L 9 12 L 0 5 L -9 12 Z" fill="#000"/>'
             '<text y="-32" font-size="15" text-anchor="middle" font-weight="bold">N</text></g>')
    o.append(text(170, 975, "GROUND FLOOR   1:100   storey height 3.00 m", 18, anchor="start", weight="bold", px=True))
    o.append(text(1180, 975, "FIRST FLOOR: identical to the ground floor", 15, anchor="end", px=True))
    o.append("</g>")
    return '<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="1000" viewBox="0 0 1200 1000">\n' + "\n".join(o) + "\n</svg>\n"


# ─── (b) the rough sketch ────────────────────────────────────────────────────

SB = 60.0          # px per m (not said on the drawing: only "10 m" is written)
BX, BY = 200.0, 160.0
BW, BD = 10.0, 7.5
rnd = random.Random(7)


def Q(x, y):
    return BX + x * SB, BY + (BD - y) * SB


def wobbly(x1, y1, x2, y2, width=2.6, over=0.12) -> str:
    """A hand-drawn stroke: a little past its ends, a little bent."""
    (ax, ay), (bx, by) = Q(x1, y1), Q(x2, y2)
    L = math.hypot(bx - ax, by - ay) or 1
    ux, uy = (bx - ax) / L, (by - ay) / L
    ax, ay = ax - ux * over * SB * rnd.random(), ay - uy * over * SB * rnd.random()
    bx, by = bx + ux * over * SB * rnd.random(), by + uy * over * SB * rnd.random()
    nx, ny = -uy, ux
    pts = []
    n = max(3, int(L / 40))
    for i in range(n + 1):
        t = i / n
        j = (rnd.random() - 0.5) * 3.2
        pts.append((ax + (bx - ax) * t + nx * j, ay + (by - ay) * t + ny * j))
    d = "M " + " L ".join(f"{x:.1f} {y:.1f}" for x, y in pts)
    return f'<path d="{d}" fill="none" stroke="#223" stroke-width="{width}" stroke-linecap="round" stroke-linejoin="round"/>'


def hand(x, y, s, size=22, rotate=0.0) -> str:
    X, Y = Q(x, y)
    return (f'<text x="{X:.1f}" y="{Y:.1f}" font-size="{size}" text-anchor="middle" fill="#223" '
            f'transform="rotate({rotate} {X:.1f} {Y:.1f})">{s}</text>')


def house_b() -> str:
    o = ['<rect width="1000" height="760" fill="#fbfaf4"/>',
         '<g font-family="Bradley Hand, Segoe Print, Comic Sans MS, cursive">']
    # the outline
    for a, b in (((0, 0), (BW, 0)), ((BW, 0), (BW, BD)), ((BW, BD), (0, BD)), ((0, BD), (0, 0))):
        o.append(wobbly(*a, *b, width=3.4))
    # the hall, north–south, entered from the south
    o.append(wobbly(4.0, 0, 4.0, BD))
    o.append(wobbly(5.4, 0, 5.4, BD))
    # west: living (south) open to the kitchen (north): a dotted line only
    o.append('<g stroke-dasharray="3 9">' + wobbly(0, 4.5, 4.0, 4.5, width=2.0) + "</g>")
    # east: bedroom south; bath and a small room north
    o.append(wobbly(5.4, 4.2, BW, 4.2))
    o.append(wobbly(7.6, 4.2, 7.6, BD))
    # the entrance: a gap in the south wall of the hall, an arrow
    gx, gy = Q(4.7, -0.15)
    o.append(f'<rect x="{Q(4.15, 0)[0]:.1f}" y="{Q(0, 0)[1] - 6:.1f}" width="{(1.1) * SB:.1f}" height="12" fill="#fbfaf4"/>')
    o.append(f'<path d="M {gx:.1f} {gy + 50:.1f} L {gx:.1f} {gy:.1f} M {gx - 9:.1f} {gy + 14:.1f} L {gx:.1f} {gy:.1f} L {gx + 9:.1f} {gy + 14:.1f}" '
             'fill="none" stroke="#223" stroke-width="2.4"/>')
    o.append(hand(4.7, -1.35, "intrare", 20))
    # names, by hand
    o.append(hand(2.0, 2.1, "LIVING", 26, -2))
    o.append(hand(2.0, 5.9, "bucătărie", 22, 1))
    o.append(hand(4.7, 3.6, "hol", 22, -90))
    o.append(hand(7.7, 2.0, "DORMITOR", 24, 1))
    o.append(hand(6.5, 5.8, "baie", 22))
    o.append(hand(8.8, 5.8, "cameră", 22, -2))
    o.append(hand(8.8, 5.25, "copil", 18, -2))
    # windows: short double ticks
    for x1, x2, y in ((0.8, 3.2, 0), (6.2, 9.0, 0), (1.0, 2.6, BD), (8.2, 9.4, BD)):
        o.append(wobbly(x1, y - 0.12, x2, y - 0.12, width=1.4, over=0))
        o.append(wobbly(x1, y + 0.12, x2, y + 0.12, width=1.4, over=0))
    # the only dimension: the overall width, above
    ya = Q(0, BD)[1] - 55
    xa, xb = Q(0, 0)[0], Q(BW, 0)[0]
    o.append(f'<path d="M {xa:.1f} {ya:.1f} L {xb:.1f} {ya + 3:.1f}" stroke="#223" stroke-width="1.6" fill="none"/>')
    for X, Yd in ((xa, ya), (xb, ya + 3)):
        o.append(f'<path d="M {X + (12 if X == xa else -12):.1f} {Yd - 7:.1f} L {X:.1f} {Yd:.1f} L {X + (12 if X == xa else -12):.1f} {Yd + 7:.1f}" stroke="#223" stroke-width="1.6" fill="none"/>')
    o.append(f'<text x="{(xa + xb) / 2:.1f}" y="{ya - 10:.1f}" font-size="26" text-anchor="middle" fill="#223">10 m</text>')
    o.append('<text x="40" y="720" font-size="22" fill="#223">casă parter — schiță</text>')
    o.append('<path d="M 930 70 L 930 20 M 920 34 L 930 20 L 940 34" stroke="#223" stroke-width="2.4" fill="none"/>'
             '<text x="930" y="94" font-size="20" font-family="Helvetica, Arial, sans-serif" text-anchor="middle" fill="#223">N</text>')
    o.append("</g>")
    return '<svg xmlns="http://www.w3.org/2000/svg" width="1000" height="760" viewBox="0 0 1000 760">\n' + "\n".join(o) + "\n</svg>\n"


if __name__ == "__main__":
    (HERE / "house-a-plan.svg").write_text(house_a(), encoding="utf-8")
    (HERE / "house-b-sketch.svg").write_text(house_b(), encoding="utf-8")
    print("written:", HERE / "house-a-plan.svg", HERE / "house-b-sketch.svg")
