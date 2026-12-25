// Minispiel Montagsmaler (M53): das Telefon des Malers zeigt Begriff und Zeichenflaeche, alle anderen raten wie beim Erklaerbaer
// (baer.js) und schauen dabei auf den Beamer. Gemalt wird auf 1000 x 750 gedachten Punkten; alle 100 ms geht das neue Stueck
// Strich hinaus. Der Server prueft jeden Zug und behaelt das Bild - nach dem Wiederverbinden holt es das Telefon mit load.

import { ErklaerbaerModul } from "./baer.js";

const BREITE = 1000;
const HOEHE = 750;
const BUENDEL_MS = 100;
const MAX_ZAHLEN = 400;
const NACHFRAGE_MS = 3000;

// Reihenfolge und Farbwerte wie MalerBild.Farben; der letzte Eintrag ist der Radierer.
const FARBEN = [
    { name: "Schwarz", wert: "#1F2937" },
    { name: "Rot", wert: "#DC2626" },
    { name: "Blau", wert: "#2563EB" },
    { name: "Grün", wert: "#16A34A" },
    { name: "Orange", wert: "#F59E0B" },
    { name: "Braun", wert: "#92400E" }
];
const RADIERER = 6;

// Wie MalerBild.Staerken: fein, dick, Radierer.
const STAERKEN = [8, 24, 60];
const ALLE_FARBEN = [...FARBEN.map(f => f.wert), "#FFFFFF"];

const TEXTE = {
    auftrag: "Male den Begriff – ohne Buchstaben und Zahlen. Der Beamer zeigt alles sofort.",
    selbst: "Du malst",
    andere: (name) => `${name} malt`
};

const grenze = (wert, max) => Math.max(0, Math.min(max, Math.round(wert)));

export class MalerModul {
    constructor({ timer, now } = {}) {
        this.timer = timer ?? { setTimeout: (f, ms) => setTimeout(f, ms), clearTimeout: (h) => clearTimeout(h) };
        this.raten = new ErklaerbaerModul({ timer, now, texte: TEXTE });
        this.senden = null;
        this.locked = true;
        this.maler = false;
        this.striche = [];
        this.farbe = 0;
        this.staerke = 0;
        this.nummer = 0;
        this.zeiger = null;
        this.stueck = [];
        this.buendelUhr = null;
        this.leerUhr = null;
        this.laedt = false;
        this.ladeUhr = null;
    }

    mount(feld) {
        const inhalt = document.createElement("div");
        inhalt.className = "maler-inhalt";

        const rateteil = document.createElement("div");
        rateteil.className = "maler-raten";
        this.raten.mount(rateteil);

        const malteil = document.createElement("div");
        malteil.className = "maler-malen";

        const blatt = document.createElement("canvas");
        blatt.className = "maler-blatt";
        blatt.width = BREITE;
        blatt.height = HOEHE;
        blatt.setAttribute("role", "img");
        blatt.setAttribute("aria-label", "Zeichenfläche");
        blatt.addEventListener("pointerdown", (e) => this.beginneStrich(e));
        blatt.addEventListener("pointermove", (e) => this.ziehe(e));
        for (const ende of ["pointerup", "pointercancel"]) blatt.addEventListener(ende, (e) => this.beendeStrich(e));

        malteil.append(blatt, this.baueWerkzeug());
        inhalt.append(rateteil, malteil);
        feld.appendChild(inhalt);
        Object.assign(this, { inhalt, rateteil, malteil, blatt });
        this.leeren();
    }

    baueWerkzeug() {
        const leiste = document.createElement("div");
        leiste.className = "maler-werkzeug";

        this.stifte = FARBEN.map((farbe, i) => {
            const taste = this.taste("", farbe.name, () => this.waehleStift(i, this.staerke === 2 ? 0 : this.staerke));
            taste.className = "maler-farbe";
            taste.style.backgroundColor = farbe.wert;
            return taste;
        });

        const staerke = this.taste("", "Strichstärke", () => this.waehleStift(this.farbe === RADIERER ? 0 : this.farbe, this.staerke === 0 ? 1 : 0));
        const radierer = this.taste("🧽 Radierer", "Radierer", () => this.waehleStift(RADIERER, 2));
        const zurueck = this.taste("↶ Zurück", "Letzten Strich zurücknehmen", () => this.nimmZurueck());
        const leer = this.taste("", "Alles löschen", () => this.loescheAlles());
        leiste.append(...this.stifte, staerke, radierer, zurueck, leer);
        Object.assign(this, { staerkeTaste: staerke, radiererTaste: radierer, leerTaste: leer });
        return leiste;
    }

    taste(text, beschriftung, aktion) {
        const knopf = document.createElement("button");
        knopf.type = "button";
        knopf.className = "maler-taste";
        knopf.textContent = text;
        knopf.setAttribute("aria-label", beschriftung);
        knopf.addEventListener("click", aktion);
        return knopf;
    }

    waehleStift(farbe, staerke) {
        this.farbe = farbe;
        this.staerke = staerke;

        // Nie allein ueber Farbe: die gewaehlte traegt einen Haken, die Staerke steht in Worten da.
        this.stifte.forEach((t, i) => {
            t.textContent = i === farbe ? "✓" : "";
            t.setAttribute("aria-pressed", String(i === farbe));
        });
        this.radiererTaste.setAttribute("aria-pressed", String(farbe === RADIERER));
        this.staerkeTaste.textContent = staerke === 1 ? "● Dick" : "• Fein";
    }

    starte(artInfo, senden) {
        this.senden = senden;
        this.striche = [];
        this.nummer = 0;
        this.verwirfStrich();
        this.waehleStift(0, 0);
        this.fragtNachLeeren(false);

        const runde = artInfo?.round ?? {};
        this.maler = !!runde.isExplainer;
        this.malteil.hidden = !this.maler;
        this.zeichneAlles();
        this.raten.starte(runde, ({ guess }) => senden({ guess }));
        this.ladeNach(artInfo);
    }

    aktualisiere(artInfo) {
        if (!this.senden) return;
        this.raten.aktualisiere(artInfo?.round ?? {});
        if (!this.maler) return;

        if (this.laedt && (artInfo?.strokes ?? []).length > 0) this.uebernimmBild(artInfo.strokes);
        else this.ladeNach(artInfo);
    }

    // Der Server hat ein Bild, dieses Telefon keines: neu verbunden. Bis es da ist, wird nicht gemalt - die Nummern liefen sonst durcheinander.
    ladeNach(artInfo) {
        if (!this.maler || this.laedt || this.striche.length > 0 || !((artInfo?.strokeCount ?? 0) > 0)) return;

        this.laedt = true;
        this.gib({ load: true });
        this.ladeUhr = this.timer.setTimeout(() => { this.laedt = false; }, NACHFRAGE_MS);
    }

    uebernimmBild(striche) {
        this.laedt = false;
        this.striche = striche.map(geladen => ({
            nummer: geladen.number, farbe: geladen.color, staerke: geladen.width, punkte: [...geladen.points]
        }));
        this.nummer = Math.max(0, ...this.striche.map(s => s.nummer));
        this.zeichneAlles();
    }

    async gib(payload) {
        try {
            await this.senden?.(payload);
        } catch {
            // Gemeldet hat es index.js.
        }
    }

    bereit() {
        return !!this.senden && this.maler && !this.locked && !this.laedt && this.raten.rest() > 0;
    }

    // --- Malen ---

    ort(e) {
        const rahmen = this.blatt.getBoundingClientRect();
        return [
            grenze((e.clientX - rahmen.left) / (rahmen.width || 1) * BREITE, BREITE),
            grenze((e.clientY - rahmen.top) / (rahmen.height || 1) * HOEHE, HOEHE)
        ];
    }

    beginneStrich(e) {
        // Ein zweiter Finger (Handballen) malt nicht mit.
        if (!this.bereit() || this.zeiger != null) return;

        e.preventDefault?.();
        this.blatt.setPointerCapture?.(e.pointerId);
        this.zeiger = e.pointerId;
        this.fragtNachLeeren(false);
        this.striche.push({ nummer: ++this.nummer, farbe: this.farbe, staerke: this.staerke, punkte: [] });
        this.nimmPunkt(this.ort(e));
    }

    ziehe(e) {
        if (this.zeiger == null || e.pointerId !== this.zeiger) return;

        // Mitten im Strich gesperrt oder Zeit um: was da ist, ist da.
        if (!this.bereit()) {
            this.verwirfStrich();
            return;
        }

        const ort = this.ort(e);
        const punkte = this.striche.at(-1).punkte;
        if (ort[0] === punkte.at(-2) && ort[1] === punkte.at(-1)) return;
        this.nimmPunkt(ort);
    }

    beendeStrich(e) {
        if (this.zeiger == null || e.pointerId !== this.zeiger) return;
        this.schickeStueck();
        this.zeiger = null;
    }

    nimmPunkt(ort) {
        const strich = this.striche.at(-1);
        strich.punkte.push(...ort);
        this.stueck.push(...ort);
        this.zeichne(strich, Math.max(0, strich.punkte.length - 4));

        if (this.stueck.length >= MAX_ZAHLEN) this.schickeStueck();
        else this.buendelUhr ??= this.timer.setTimeout(() => this.schickeStueck(), BUENDEL_MS);
    }

    schickeStueck() {
        if (this.buendelUhr != null) this.timer.clearTimeout(this.buendelUhr);
        this.buendelUhr = null;
        if (this.stueck.length === 0) return;

        const strich = this.striche.at(-1);
        const points = this.stueck;
        this.stueck = [];
        this.gib({ stroke: strich.nummer, color: strich.farbe, width: strich.staerke, points });
    }

    verwirfStrich() {
        if (this.buendelUhr != null) this.timer.clearTimeout(this.buendelUhr);
        this.buendelUhr = null;
        this.stueck = [];
        this.zeiger = null;
    }

    nimmZurueck() {
        if (!this.bereit() || this.zeiger != null || this.striche.length === 0) return;
        this.striche.pop();
        this.zeichneAlles();
        this.gib({ undo: true });
    }

    // Zweimal tippen: ein Bild ist schnell geloescht und nicht wieder da.
    loescheAlles() {
        if (!this.bereit() || this.zeiger != null || this.striche.length === 0) return;
        if (this.leerUhr == null) {
            this.fragtNachLeeren(true);
            return;
        }
        this.fragtNachLeeren(false);
        this.striche = [];
        this.zeichneAlles();
        this.gib({ clear: true });
    }

    fragtNachLeeren(an) {
        if (this.leerUhr != null) this.timer.clearTimeout(this.leerUhr);
        this.leerUhr = an ? this.timer.setTimeout(() => this.fragtNachLeeren(false), NACHFRAGE_MS) : null;
        this.leerTaste.textContent = an ? "🗑 Wirklich?" : "🗑 Leeren";
    }

    // --- Das Blatt ---

    zeichneAlles() {
        const stift = this.blatt.getContext?.("2d");
        if (!stift) return;
        stift.fillStyle = "#FFFFFF";
        stift.fillRect(0, 0, BREITE, HOEHE);
        this.striche.forEach(s => this.zeichne(s, 0));
    }

    zeichne(strich, ab) {
        const stift = this.blatt.getContext?.("2d");
        if (!stift) return;
        const p = strich.punkte;
        stift.strokeStyle = ALLE_FARBEN[strich.farbe];
        stift.lineWidth = STAERKEN[strich.staerke];
        stift.lineCap = stift.lineJoin = "round";
        stift.beginPath();
        stift.moveTo(p[ab], p[ab + 1]);
        // Ein einzelner Punkt braucht eine Linie auf sich selbst, sonst malt der Browser nichts.
        if (p.length - ab < 4) stift.lineTo(p[ab], p[ab + 1]);
        for (let i = ab + 2; i < p.length; i += 2) stift.lineTo(p[i], p[i + 1]);
        stift.stroke();
    }

    // --- Ende ---

    zeigeErgebnis(artInfo) {
        this.halte();
        this.raten.zeigeErgebnis(artInfo?.round ?? {});
    }

    zeigeEnde(artInfo) {
        this.halte();
        this.raten.zeigeEnde(artInfo?.round ?? {});
    }

    halte() {
        this.senden = null;
        this.maler = false;
        this.verwirfStrich();
        this.fragtNachLeeren(false);
        if (this.ladeUhr != null) this.timer.clearTimeout(this.ladeUhr);
        this.ladeUhr = null;
        this.laedt = false;
        this.striche = [];
        this.malteil.hidden = true;
    }

    leeren() {
        this.halte();
        this.raten.leeren();
    }

    setLocked(locked) {
        this.locked = !!locked;
        this.raten.setLocked(locked);
    }

    dispose() {
        if (this.malteil) this.halte();
        this.raten.dispose();
    }
}
