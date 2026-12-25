#!/usr/bin/env python3
"""Erzeugt die beiden Demovideos samt Ton (M66) nach Quizzer.Logic/Demo/Medien.

    python3 tools/Demovideos/erzeugen.py

Braucht Pillow, NumPy und ffmpeg mit libx264. Alles ist gezeichnet und gerechnet, es steckt kein fremdes
Material darin. Die Dateinamen verraten die Loesung mit Absicht nicht.
"""
import math
import subprocess
import tempfile
import wave
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ZIEL = Path(__file__).resolve().parents[2] / "Quizzer.Logic" / "Demo" / "Medien"
BREITE, HOEHE, BILDER_JE_SEKUNDE, ABTASTRATE = 1280, 720, 30, 44100


def weich(t):
    """Sanft anfahren und abbremsen, t in 0..1."""
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def verlauf(oben, unten):
    anteil = np.linspace(0, 1, HOEHE)[:, None, None]
    zeilen = np.array(oben) * (1 - anteil) + np.array(unten) * anteil
    return Image.fromarray(np.broadcast_to(zeilen, (HOEHE, BREITE, 3)).round().astype(np.uint8))


def scheibe(radius, farbe):
    """Ein Kreis mit glattem Rand, als Bild mit Transparenz."""
    fein = Image.new("L", (radius * 8, radius * 8))
    ImageDraw.Draw(fein).ellipse((0, 0, radius * 8 - 1, radius * 8 - 1), fill=255)
    bild = Image.new("RGBA", (radius * 2, radius * 2), farbe + (0,))
    bild.putalpha(fein.resize((radius * 2, radius * 2), Image.LANCZOS))
    return bild


def schein(radius, farbe, abfall):
    """Ein runder Lichtschein, der nach aussen auf null faellt."""
    y, x = np.mgrid[-radius:radius, -radius:radius]
    abstand = np.clip(np.hypot(x, y) / radius, 0, 1)
    alpha = (255 * (1 - abstand) ** abfall).astype(np.uint8)
    bild = Image.new("RGB", (radius * 2, radius * 2), farbe).convert("RGBA")
    bild.putalpha(Image.fromarray(alpha))
    return bild


def mitte(bild, auflage, x, y, deckung=1.0):
    """Legt die Auflage mittig auf den Punkt."""
    maske = auflage.getchannel("A")
    if deckung < 1:
        maske = maske.point(lambda a: int(a * deckung))
    bild.paste(auflage, (round(x - auflage.width / 2), round(y - auflage.height / 2)), maske)


def finsternis():
    """Der Mond zieht vor die Sonne; es wird dunkel, Sterne und Korona erscheinen."""
    dauer, radius, sx, sy = 12.0, 130, BREITE // 2, 300
    tag, nacht = verlauf((92, 160, 222), (206, 226, 240)), verlauf((8, 10, 30), (70, 48, 60))
    huegel = Image.new("L", (BREITE, HOEHE))
    punkte = [(x, 610 + 28 * math.sin(x / 150) + 16 * math.sin(x / 61 + 2)) for x in range(0, BREITE + 8, 8)]
    ImageDraw.Draw(huegel).polygon(punkte + [(BREITE, HOEHE), (0, HOEHE)], fill=255)
    zufall = np.random.default_rng(7)
    sterne = [(int(zufall.integers(BREITE)), int(zufall.integers(540)), int(zufall.integers(1, 3))) for _ in range(140)]
    stift = ImageDraw.Draw(nacht)
    for x, y, r in sterne:
        stift.ellipse((x - r, y - r, x + r, y + r), fill=(225, 230, 255))
    sonne, licht = scheibe(radius, (255, 236, 170)), schein(420, (255, 226, 150), 2.2)
    korona, mond = schein(360, (236, 240, 255), 1.7), scheibe(radius + 4, (14, 14, 26))
    himmelsfarbe_tag = tag.getpixel((sx, sy))

    for i in range(int(dauer * BILDER_JE_SEKUNDE)):
        t = i / BILDER_JE_SEKUNDE
        # Von links herein, zwischen 5,5 und 7,5 s genau davor, nach rechts hinaus.
        weg = -1 + weich((t - 0.5) / 5) + weich((t - 7.5) / 5)
        versatz = weg * (2 * radius + 40)
        bedeckt = max(0.0, 1 - abs(versatz) / (2 * radius))
        dunkel = weich((bedeckt - 0.55) / 0.45)
        bild = Image.blend(tag, nacht, dunkel)
        mitte(bild, licht, sx, sy, 1 - 0.95 * dunkel)
        mitte(bild, korona, sx, sy, weich((bedeckt - 0.93) / 0.07))
        mitte(bild, sonne, sx, sy)
        # Der Mond ist am Taghimmel unsichtbar - sichtbar ist nur, was er von der Sonne abdeckt.
        scheibenmaske = Image.new("L", mond.size)
        scheibenmaske.paste(sonne.getchannel("A"), (round(-versatz) + 4, 4))
        farbe = tuple(round(a * (1 - dunkel) + b * dunkel) for a, b in zip(himmelsfarbe_tag, (14, 14, 26)))
        maske = Image.fromarray(np.minimum(np.asarray(mond.getchannel("A")), np.asarray(scheibenmaske)))
        bild.paste(farbe, (round(sx + versatz - mond.width / 2), sy - mond.height // 2), maske)
        vorne = tuple(round(a * (1 - 0.85 * dunkel)) for a in (58, 96, 62))
        bild.paste(vorne, (0, 0), huegel)
        yield bild

    zeit = np.arange(int(dauer * ABTASTRATE)) / ABTASTRATE
    huelle = np.minimum(1, zeit / 2) * np.minimum(1, (dauer - zeit) / 2)
    klang = sum(np.sin(2 * np.pi * f * zeit) * (0.6 + 0.4 * np.sin(2 * np.pi * s * zeit)) for f, s in
                ((110, 0.11), (164.8, 0.17), (220, 0.07), (329.6, 0.13)))
    yield klang * huelle * 0.12


BECHER_Y, PLAETZE = 440, (330, 640, 950)

# Welche zwei Plaetze je Zug tauschen. Die Kugel startet in der Mitte (Platz 1) und endet rechts (Platz 2).
ZUEGE = ((0, 1), (0, 2), (1, 2), (0, 1), (1, 2), (0, 1), (0, 2), (1, 2))


def becher():
    fein = Image.new("RGBA", (880, 1040))
    stift = ImageDraw.Draw(fein)
    stift.polygon([(200, 40), (680, 40), (860, 960), (20, 960)], fill=(196, 60, 48, 255))
    stift.ellipse((200, 0, 680, 80), fill=(222, 92, 76, 255))
    stift.ellipse((20, 900, 860, 1020), fill=(166, 44, 36, 255))
    stift.polygon([(255, 90), (330, 90), (230, 900), (130, 890)], fill=(228, 112, 96, 255))
    stift.polygon([(72, 700), (808, 700), (828, 800), (52, 800)], fill=(246, 214, 130, 255))
    return fein.resize((220, 260), Image.LANCZOS)


def huetchen():
    """Drei Becher, eine Kugel: erst zeigen, dann achtmal tauschen. Das Ende bleibt verdeckt."""
    vorlauf, je_zug, nachlauf = 2.6, 0.72, 2.0
    dauer = vorlauf + je_zug * len(ZUEGE) + nachlauf
    grund = verlauf((26, 40, 66), (44, 66, 98))
    ImageDraw.Draw(grund).rectangle((0, 500, BREITE, HOEHE), fill=(112, 74, 46))
    ImageDraw.Draw(grund).rectangle((0, 500, BREITE, 512), fill=(148, 102, 64))
    form, kugel = becher(), scheibe(38, (250, 204, 60))
    schatten = Image.new("RGBA", (260, 60))
    ImageDraw.Draw(schatten).ellipse((20, 14, 240, 46), fill=(0, 0, 0, 120))
    schatten = schatten.filter(ImageFilter.GaussianBlur(6))
    # belegung[p] = welcher Becher gerade auf Platz p steht
    belegung = [0, 1, 2]

    for i in range(int(dauer * BILDER_JE_SEKUNDE)):
        t = i / BILDER_JE_SEKUNDE
        zug = int((t - vorlauf) // je_zug) if t >= vorlauf else -1
        stand = list(belegung)
        for a, b in ZUEGE[:max(0, zug)]:
            stand[a], stand[b] = stand[b], stand[a]
        orte = {stand[p]: (PLAETZE[p], BECHER_Y, 0) for p in range(3)}
        if 0 <= zug < len(ZUEGE):
            a, b = ZUEGE[zug]
            s = weich((t - vorlauf - zug * je_zug) / (je_zug * 0.92))
            bogen = 60 * math.sin(math.pi * s)
            weite = PLAETZE[b] - PLAETZE[a]
            orte[stand[a]] = (PLAETZE[a] + weite * s, BECHER_Y + bogen, 1)
            orte[stand[b]] = (PLAETZE[b] - weite * s, BECHER_Y - bogen, -1)
        # Am Anfang hebt sich der mittlere Becher und zeigt die Kugel.
        hub = 190 * (weich((t - 0.3) / 0.5) - weich((t - 1.6) / 0.6))
        bild = grund.copy()
        for nummer, (x, y, _) in sorted(orte.items(), key=lambda o: o[1][2]):
            mitte(bild, schatten, x, y + 122)
            if nummer == 1 and hub > 0.5:
                mitte(bild, kugel, x, y + 84)
            mitte(bild, form, x, y - (hub if nummer == 1 else 0))
        yield bild

    zeit = np.arange(int(dauer * ABTASTRATE)) / ABTASTRATE
    klang = np.zeros_like(zeit)
    rauschen = np.random.default_rng(3).standard_normal(len(zeit))
    rauschen = np.convolve(rauschen, np.ones(24) / 24, "same")
    for z in range(len(ZUEGE)):
        s = (zeit - vorlauf - z * je_zug) / (je_zug * 0.92)
        klang += np.where((s > 0) & (s < 1), np.sin(np.pi * np.clip(s, 0, 1)) ** 2, 0) * rauschen * 0.9
    for schlag in (2.2, vorlauf + je_zug * len(ZUEGE)):
        t = zeit - schlag
        klang += np.where(t > 0, np.sin(2 * np.pi * 190 * t) * np.exp(-28 * np.clip(t, 0, None)), 0) * 0.6
    yield klang


def schreibe(name, quelle):
    ZIEL.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as ordner:
        stumm, ton = Path(ordner) / "stumm.mp4", Path(ordner) / "ton.wav"
        # H.264 mit yuv420p und AAC: das spielt Windows ohne Zusatz ab.
        bildstrom = subprocess.Popen(
            ["ffmpeg", "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{BREITE}x{HOEHE}",
             "-r", str(BILDER_JE_SEKUNDE), "-i", "-", "-c:v", "libx264", "-preset", "slow", "-crf", "23",
             "-pix_fmt", "yuv420p", str(stumm)], stdin=subprocess.PIPE)
        for teil in quelle:
            if isinstance(teil, Image.Image):
                bildstrom.stdin.write(teil.tobytes())
                continue
            with wave.open(str(ton), "wb") as datei:
                datei.setparams((1, 2, ABTASTRATE, 0, "NONE", ""))
                datei.writeframes((np.clip(teil, -1, 1) * 32000).astype("<i2").tobytes())
        bildstrom.stdin.close()
        if bildstrom.wait() != 0:
            raise SystemExit("ffmpeg ist gescheitert")
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", stumm, "-i", ton, "-c:v", "copy", "-c:a", "aac", "-b:a", "96k",
                        "-map_metadata", "-1", "-movflags", "+faststart", "-shortest", ZIEL / name], check=True)
    print(name, (ZIEL / name).stat().st_size, "Bytes")


if __name__ == "__main__":
    schreibe("demo-video-1.mp4", finsternis())
    schreibe("demo-video-2.mp4", huetchen())
