# %% [markdown] id="start"
# # Casa B, din schița `house-b-sketch.png`
#
# Făcut de skill-ul **plan-to-shell** dintr-o schiță de mână a parterului, pe care e scrisă o singură cotă: lățimea
# totală, **10 m**. Scara a fost luată din ea (600 px = 10 m, deci 60 px/m); restul e măsurat pe desen și rotunjit la
# 10 cm. Interpretarea de mai jos i-a fost arătată utilizatorului și confirmată înainte de construire.
#
# | Ce | Din schiță |
# |---|---|
# | Corp | 10.00 × 7.50 m (adâncimea măsurată: 450 px), doar parter |
# | Hol | nord–sud, 1.40 m lățime, la 4.00 m de fațada de vest; intrarea pe sud, în hol |
# | Vest | living la sud (4.00 × 4.50 ≈ 18.0 m²), bucătărie la nord (4.00 × 3.00 ≈ 12.0 m²), **deschise** (linie punctată) |
# | Est | dormitor la sud (4.60 × 4.20 ≈ 19.3 m²); la nord baie (2.20 × 3.30 ≈ 7.3 m²) și cameră copil (2.40 × 3.30 ≈ 7.9 m²) |
# | ? | ușile nu sunt desenate (din hol, presupus); ferestrele doar aproximativ; acoperișul nu e desenat; fără axe |
#
# Fără axe pe desen: liniile sunt libere, fiecare cu referința ei (holul de la fațada de vest, a doua linie a holului
# la 1.40 de prima, cu lacătul), ca la o schimbare a unei cote să se miște cum te aștepți.

# %% [calc] id="parametri"
# # Corpul (lățimea e cota scrisă; adâncimea e măsurată pe schiță)
# latime = 10.00 m
# adancime = 7.50 m
# # Holul
# x_hol = 4.00 m
# latime_hol = 1.40 m
# # Linia living | bucătărie, de la fațada de sud; linia dormitor | baie, de la fațada de sud; baie | cameră, de la vest
# y_bucatarie = 4.50 m
# y_dormitor = 4.20 m
# x_baie = 7.60 m
# # Grosimi
# t_shell = 0.38 m
# t_part = 0.10 m
# t_slab = 0.20 m

# %% id="setup"
import time

PAUSE = globals().get("PAUSE", 1.5)
etaje = sorted((s for s in lapin.model.of("IfcBuildingStorey") if (s.attrs.get("elevation") or 0) >= 0),
               key=lambda s: s.attrs.get("elevation") or 0)
P = etaje[0].name
print("Etaje:", ", ".join(s.name for s in etaje), "— schița are doar parter")


def arata(pas, etaj=None):
    casa.show(pas, etaj)
    if PAUSE:
        time.sleep(PAUSE)


def celula(etaj, x, y):
    """Celula unui etaj care conține punctul (x, y)."""
    for c in casa.cells(etaj):
        for x1, y1, x2, y2 in c["rects"] or []:
            if x1 - 1e-6 <= x <= x2 + 1e-6 and y1 - 1e-6 <= y <= y2 + 1e-6:
                return c["id"]
    raise KeyError(f"Nicio celulă pe {etaj} la ({x}, {y})")


# %% id="corp"
try:
    casa = lapin.shell.get("Casa B")
    print("Anvelopa Casa B există: o păstrez.")
except KeyError:
    casa = lapin.shell.create("Casa B", rectangle=(0, 0, latime, adancime))
    casa.set(Top=etaje[0].attrs.get("height") or 3.0)     # doar parterul: schița nu are etaj
casa.set(W=latime, D=adancime)
for s in casa.storeys:
    print(f"{s['name']}: {s['area']:.2f} m²")
arata("body")

# %% id="cutite"
def cutit(id, dir, urmeaza=False, **ref):
    """O linie adăugată o singură dată (după id). Cu urmeaza=True, referința ei e pusă din nou la fiecare rulare, ca o
    schimbare a parametrului s-o mute (o linie legată de o valoare, value=..., o urmează oricum)."""
    if not any(k["id"] == id for k in casa.knives(P)):
        casa.knife(dir, id=id, storey=P, **ref)
    elif urmeaza:
        casa.set_knife(id, **{k: v for k, v in ref.items() if k not in ("to", "from_")})

casa.inputs(x_hol=x_hol, latime_hol=latime_hol, y_bucatarie=y_bucatarie, y_dormitor=y_dormitor, x_baie=x_baie)
cutit("hol_v", "x", value="x_hol")                                  # la x_hol de fațada de vest
cutit("hol_e", "x", urmeaza=True, ref="hol_v", offset=latime_hol)  # 1.40 de linia de vest a holului: o urmează
cutit("bucatarie", "y", value="y_bucatarie", to="hol_v")            # de la fațada de vest până la hol (un T)
cutit("dormitor", "y", value="y_dormitor", from_="hol_e")           # de la hol până la fațada de est
cutit("baie", "x", value="x_baie", from_="dormitor")                # de la dormitor până la fațada de nord
for k in casa.knives(P):
    print(f"  {k['id']:<10} {k['dir']} = {k['at']:.2f}  ({k['label']}{', lacăt' if k.get('locked') else ''})")
arata("knives", P)

# %% id="incaperi"
program = [("living", "Living", 18.0, "Living"), ("bucatarie", "Kitchen", 12.0, "Bucătărie"),
           ("hol", "Circulation", 10.5, "Hol"), ("dormitor", "Bedroom", 19.3, "Dormitor"),
           ("baie", "Bath", 7.3, "Baie"), ("copil", "Bedroom", 7.9, "Cameră copil")]
for id, functie, tinta, nume in program:
    casa.room(id, functie, name=nume)          # schița nu scrie arii: fără ținte, comparăm cu ariile măsurate
x_hol_e = x_hol + latime_hol
casa.assign(P, celula(P, x_hol / 2, y_bucatarie / 2), "living")
casa.assign(P, celula(P, x_hol / 2, (y_bucatarie + adancime) / 2), "bucatarie")
casa.assign(P, [c["id"] for c in casa.cells(P) if all(x_hol - 1e-6 <= r[0] and r[2] <= x_hol_e + 1e-6 for r in c["rects"])], "hol")
casa.assign(P, celula(P, (x_hol_e + latime) / 2, y_dormitor / 2), "dormitor")
casa.assign(P, celula(P, (x_hol_e + x_baie) / 2, (y_dormitor + adancime) / 2), "baie")
casa.assign(P, celula(P, (x_baie + latime) / 2, (y_dormitor + adancime) / 2), "copil")
casa.needs("bucatarie ~ living: open", "living door hol", "dormitor door hol", "baie door hol", "copil door hol",
           "hol facade S")
for p in casa.programme:
    print(f"  {p.get('name') or p['id']:<13} {p['area']:6.2f} m² (celule, brut)")
arata("rooms", P)

# %% id="roluri"
casa.edge(P, "bucatarie", "living", "open")
print("Bucătărie | living: deschis (linia punctată din schiță).")
arata("roles", P)

# %% id="stil"
reguli = lapin.styles("Modern", slab=t_slab, entrance="S", types={"shell": t_shell, "partition": t_part})
lapin.styles.save("Casa B", reguli)
casa.style("Casa B")
arata("style")

# %% id="construire"
rezultat = casa.build()
print("Construit:", ", ".join(f"{n} {k}" for k, n in (rezultat.get("counts") or {}).items() if n))
for w in rezultat.get("warnings") or []:
    print("  !", w)

# %% [markdown] id="p-comparare"
# ## Comparația cu schița
#
# La prima rulare: toate ariile în ±10 %, dar **camera copilului nu are latură spre hol** (în schiță se intră în ea doar
# prin baie sau dormitor): verificarea `copil door hol` e ✗, iar lățimea (2.20 m net) și aria (6.8 m² net) sunt sub
# minimele orientative ale Lapin pentru un dormitor. Propuneri date utilizatorului: (1) intrare din dormitor
# (`copil door dormitor` în loc de `copil door hol`); (2) holul prelungit spre est pe linia dormitorului; (3) baia și
# camera schimbate între ele nu ajută (niciuna nu atinge holul). Se aplică doar varianta aleasă de utilizator.

# %% id="comparare"
masurat = {"Living": 18.00, "Bucătărie": 12.00, "Hol": 10.50, "Dormitor": 19.32, "Baie": 7.26, "Cameră copil": 7.92}
casa = lapin.shell.get("Casa B")
nume = {p["id"]: p.get("name") or p["id"] for p in casa.programme}
etaj_nume = {s.id: s.name for s in lapin.model.of("IfcBuildingStorey")}
net = {}
for e in lapin.model.of("IfcSpace"):
    if isinstance(e.attrs.get("spaceLayout"), dict):
        q = {x["name"]: x["value"] for g in lapin.quantities(e.id) or [] for x in g.get("quantities") or []}
        net[e.name] = q.get("NetFloorArea")
diferente = []
for s in casa.storeys:
    brut = {}
    for c in s["cells"]:
        if c.get("space"):
            brut[nume[c["space"]]] = brut.get(nume[c["space"]], 0) + c["area"]
    print(f"{s['name']}: contur {s['area']:.2f} m²")
    print(f"  {'încăpere':<13} {'brut':>6} {'net':>6} {'schiță':>7}")
    for n, a in sorted(brut.items()):
        m = masurat.get(n)
        semn = "✓" if m and abs(a - m) <= 0.10 * m else "✗"
        if semn == "✗":
            diferente.append(f"{n}: {a:.2f} m² față de {m:.2f} din schiță")
        print(f"  {n:<13} {a:6.2f} {round(net.get(n) or 0, 2):6.2f} {m:7.2f} {semn}")
rele = [c for c in casa.checks if not c.get("ok")]
print(f"Verificări: {len(casa.checks) - len(rele)} ✓, {len(rele)} ✗")
for c in rele:
    print("  ✗", c.get("need"), "—", c.get("why"))
from collections import Counter
print("Pereți pe etaj:", dict(Counter(etaj_nume.get(w.storey) for w in lapin.model.of("IfcWall"))))
print("Uși:", len(list(lapin.model.of("IfcDoor"))), "ferestre:", len(list(lapin.model.of("IfcWindow"))))
print("Diferențe față de schiță:", "; ".join(diferente) or "niciuna peste ±10 %")
