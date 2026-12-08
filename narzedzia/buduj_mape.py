import json, math
from PIL import Image, ImageDraw

# --- zmierzone na mapa_7.png (px) ---
Y_TOP, Y_MID, Y_BOT = 964, 1816, 2685          # srodek drogi na 3 prostych
RC = (2949, (Y_TOP + Y_MID) / 2)                # srodek prawego zakretu
LC = (983, (Y_MID + Y_BOT) / 2)                 # srodek lewego zakretu
R_R = (Y_MID - Y_TOP) / 2                       # promien srodka drogi, prawy zakret
R_L = (Y_BOT - Y_MID) / 2
OFF = 83                                        # srodek pasa = 1/4 szerokosci drogi (333 px)
TOR_LV_X, TOR_LH_Y = 192, 2270                  # osie torow
TOR_POL = 79                                    # pol szerokosci torowiska (z podkladami)
MARG = 20                                       # margines strefy przejazdu
W_X0, W_X1 = 1150, 2450                         # A jedzie po pasie B miedzy tymi x (zapora ok. 1255-2345)
STREFA_W = (1003 - 1, 2650 + 1)                 # strefa W: od poczatku do konca zjazdu A na pas B
W = 4267; H = 3200


def luk(c, r, a0, a1, krok=6):
    n = max(2, int(abs(a1 - a0) / krok))
    return [(c[0] + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             c[1] + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def pas_A():
    # A: wjazd lewa krawedz gora -> w prawo, prawy pas = poludniowa polowa
    yT, yM, yB = Y_TOP + OFF, Y_MID - OFF, Y_BOT + OFF
    p = [(0, yT), (RC[0], yT)]
    p += luk(RC, R_R - OFF, -90, 90)[1:]          # zakret prawy (wewnetrzny), w dol
    # srodek: jedzie w lewo; gorny pas zamkniety zapora -> przejazd na dolny pas w zwezeniu
    yW = Y_MID + OFF
    p += [(2650, yM), (W_X1, yW), (W_X0, yW), (LC[0] + 20, yM)]
    p += [(LC[0], yM)]
    p += luk(LC, R_L + OFF, -90, -270)[1:]        # zakret lewy (zewnetrzny), w dol
    p += [(W, yB)]
    return p


def pas_B():
    yT, yM, yB = Y_TOP - OFF, Y_MID + OFF, Y_BOT - OFF
    p = [(W, yB), (LC[0], yB)]
    p += luk(LC, R_L - OFF, 90, 270)[1:]          # zakret lewy (wewnetrzny), w gore
    p += [(RC[0], yM)]
    p += luk(RC, R_R + OFF, 90, -90)[1:]          # zakret prawy (zewnetrzny), w gore
    p += [(0, yT)]
    return p


def tor_LH():
    return [(-1000, TOR_LH_Y), (W + 1000, TOR_LH_Y)]


def tor_LV():
    return [(TOR_LV_X, -1000), (TOR_LV_X, H + 1000)]


def dlugosci(p):
    s = [0.0]
    for a, b in zip(p, p[1:]):
        s.append(s[-1] + math.dist(a, b))
    return s


def przedzialy(p, w_strefie, krok=2.0):
    """przedzialy s, w ktorych punkt sciezki jest w strefie (gesto probkujemy)"""
    s = dlugosci(p)
    wynik, start, poprz = [], None, None
    for i in range(len(p) - 1):
        (x0, y0), (x1, y1) = p[i], p[i + 1]
        n = max(1, int((s[i + 1] - s[i]) / krok))
        for k in range(n):
            t = k / n
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            sv = s[i] + (s[i + 1] - s[i]) * t
            if w_strefie(x, y):
                if start is None: start = sv
                poprz = sv
            elif start is not None:
                wynik.append([round(start, 1), round(poprz, 1)]); start = None
    if start is not None: wynik.append([round(start, 1), round(poprz, 1)])
    return wynik


strefa_V1 = lambda x, y: TOR_LV_X - TOR_POL - MARG <= x <= TOR_LV_X + TOR_POL + MARG and 700 < y < 1250
strefa_H1 = lambda x, y: TOR_LH_Y - TOR_POL - MARG <= y <= TOR_LH_Y + TOR_POL + MARG and x > 300
strefa_W = lambda x, y: STREFA_W[0] <= x <= STREFA_W[1] and 1600 < y < 2050
strefa_D = lambda x, y: (TOR_LV_X - TOR_POL - MARG <= x <= TOR_LV_X + TOR_POL + MARG and
                         TOR_LH_Y - TOR_POL - MARG <= y <= TOR_LH_Y + TOR_POL + MARG)
widok = lambda x, y: 0 <= x <= W and 0 <= y <= H

sciezki = {"A": pas_A(), "B": pas_B(), "LH": tor_LH(), "LV": tor_LV()}
mapa = {"mapa": 7, "szerokosc": W, "wysokosc": H, "sciezki": {}}
for nazwa, p in sciezki.items():
    s = dlugosci(p)
    strefy = {}
    DROGA_POL = 166                                 # pol szerokosci drogi
    tor_V1 = lambda x, y: Y_TOP - DROGA_POL - MARG <= y <= Y_TOP + DROGA_POL + MARG
    tor_H1 = lambda x, y: LC[0] - R_L - DROGA_POL - MARG <= x <= LC[0] - R_L + DROGA_POL + MARG
    testy = {"A": [("V1", strefa_V1), ("H1", strefa_H1), ("W", strefa_W)],
             "B": [("V1", strefa_V1), ("H1", strefa_H1), ("W", strefa_W)],
             "LH": [("H1", tor_H1), ("D", strefa_D), (nazwa, widok)],
             "LV": [("V1", tor_V1), ("D", strefa_D), (nazwa, widok)]}[nazwa]
    for z, f in testy:
        prz = przedzialy(p, f)
        if prz: strefy[z] = prz[0]
    e = {"punkty": [[round(x, 1), round(y, 1)] for x, y in p],
         "dlugosc": round(s[-1], 1), "strefy": strefy}
    if nazwa in ("A", "B"):
        # linia zatrzymania 10 px przed kazda strefa (osobno dla kierunku, bo osobna sciezka)
        e["stop"] = {z: round(v[0] - 10, 1) for z, v in strefy.items()}
    else:
        # semafory wjazdowe poza widocznym obszarem: "+" przed poczatkiem widoku, "-" za koncem
        wid = strefy[nazwa]
        e["semafor"] = {"+": round(wid[0] - 50, 1), "-": round(wid[1] + 50, 1)}
    mapa["sciezki"][nazwa] = e

json.dump(mapa, open("mapa.json", "w"), indent=1)

# --- podglad: naklad na mapie ---
img = Image.open("mapa_7.png").convert("RGB")
d = ImageDraw.Draw(img)
kol = {"A": (0, 200, 0), "B": (0, 120, 255), "LH": (255, 0, 255), "LV": (255, 140, 0)}


def pkt(p, s0):
    s = dlugosci(p)
    for i in range(len(p) - 1):
        if s[i] <= s0 <= s[i + 1]:
            t = (s0 - s[i]) / max(1e-9, s[i + 1] - s[i])
            return (p[i][0] + (p[i + 1][0] - p[i][0]) * t, p[i][1] + (p[i + 1][1] - p[i][1]) * t)
    return p[-1]


for n, p in sciezki.items():
    d.line(p, fill=kol[n], width=12)
    for z, (a, b) in mapa["sciezki"][n]["strefy"].items():
        if z in ("LH", "LV"): continue
        for sv in (a, b):
            x, y = pkt(p, sv); d.ellipse([x - 22, y - 22, x + 22, y + 22], outline=(255, 0, 0), width=8)
    for z, sv in mapa["sciezki"][n].get("stop", {}).items():
        x, y = pkt(p, sv); d.rectangle([x - 14, y - 14, x + 14, y + 14], fill=(255, 255, 0))
img.resize((W // 3, H // 3)).save("podglad.png")
print(json.dumps({n: {"dl": e["dlugosc"], "strefy": e["strefy"]} for n, e in mapa["sciezki"].items()}, indent=1))
