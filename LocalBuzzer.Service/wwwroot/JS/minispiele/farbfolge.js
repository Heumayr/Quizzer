// Minispiel Farbfolge (M53): das Telefon zeigt eine Folge, danach tippt man sie nach. Vier Felder, jedes mit eigener Farbe UND eigenem
// Zeichen. Ob es stimmt, prueft der Server und schickt dann die laengere Folge - oder das Spiel ist fuer dieses Telefon vorbei.

import { Partymodul } from "./partymodul.js";

const FELDER = [
    { name: "Rot, Kreis", zeichen: "●" },
    { name: "Blau, Dreieck", zeichen: "▲" },
    { name: "Grün, Quadrat", zeichen: "■" },
    { name: "Gelb, Stern", zeichen: "★" }
];

const VORLAUF_MS = 600;
const TIPP_MS = 160;

// So viel von jedem Schritt leuchtet das Feld; der Rest ist die Pause, die zwei gleiche Farben trennt.
const LEUCHTANTEIL = 0.7;

export function laengeText(n) {
    return n > 0 ? `Deine längste Folge: ${n} Farben` : "Noch keine Folge geschafft";
}

export function endeText(artInfo) {
    const namen = artInfo?.winnerNames ?? [];
    const eigen = `${laengeText(artInfo?.ownLength ?? 0)}.`;

    if (artInfo?.isWinner) return `🏆 Gewonnen! ${eigen}`;
    return namen.length > 0 ? `${eigen} Die längste schaffte ${namen.join(", ")}: ${artInfo?.winnerLength ?? 0} Farben.` : eigen;
}

export class FarbfolgeModul extends Partymodul {
    baue(inhalt) {
        const brett = document.createElement("div");
        brett.className = "farbfolge-brett";
        this.felder = FELDER.map((feld, i) => {
            const taste = document.createElement("button");
            taste.type = "button";
            taste.className = "farbfolge-feld";
            taste.dataset.farbe = String(i);
            taste.textContent = feld.zeichen;
            taste.setAttribute("aria-label", feld.name);
            taste.addEventListener("click", () => this.tippe(i));
            brett.appendChild(taste);
            return taste;
        });
        this.brett = brett;
        this.uhren = new Set();
        inhalt.append(brett);
    }

    beginne() {
        this.laenge = 0;
        this.eigene = 0;
        this.folge = [];
        this.getippt = [];
        this.spieltVor = false;
        this.brett.hidden = false;
        this.hinweis.textContent = "Gleich kommt die Folge …";
    }

    zeige(artInfo) {
        this.stelleUhr(artInfo?.remainingMs, artInfo?.durationSeconds);
        this.eigene = artInfo?.ownLength ?? 0;

        const laenge = artInfo?.length ?? 0;
        // Dieselbe Laenge nach einer Abgabe heisst: der Server hat sie nicht genommen - noch einmal zeigen.
        if (laenge === 0 || (laenge === this.laenge && !this.wartet)) return;

        this.laenge = laenge;
        this.folge = artInfo?.sequence ?? [];
        this.schritt = artInfo?.stepMs ?? 650;
        this.spieleVor();
    }

    spieleVor() {
        this.stoppeUhren();
        this.getippt = [];
        this.spieltVor = true;
        this.hinweis.textContent = `Merk dir ${this.laenge} Farben!`;

        this.folge.forEach((farbe, i) => this.spaeter(VORLAUF_MS + i * this.schritt, () => this.leuchte(farbe, this.schritt * LEUCHTANTEIL)));
        this.spaeter(VORLAUF_MS + this.folge.length * this.schritt, () => {
            this.spieltVor = false;
            this.zeigeFortschritt();
        });
    }

    async tippe(farbe) {
        if (!this.bereit() || this.spieltVor || this.laenge === 0 || this.getippt.length >= this.laenge) return;

        this.leuchte(farbe, TIPP_MS);
        this.getippt.push(farbe);
        this.zeigeFortschritt();
        if (this.getippt.length === this.laenge) await this.gib({ length: this.laenge, colors: [...this.getippt] });
    }

    // Keine Antwort: dieselbe Folge noch einmal, sonst stuende das Telefon mit einer vollen Eingabe da.
    antwortBlieb() {
        super.antwortBlieb();
        if (this.senden) this.spieleVor();
    }

    zeigeFortschritt() {
        this.hinweis.textContent = `Tippe die Folge nach: ${this.getippt.length} von ${this.laenge}`;
    }

    leuchte(farbe, ms) {
        const feld = this.felder[farbe];
        feld?.classList.add("farbfolge-an");
        this.spaeter(ms, () => feld?.classList.remove("farbfolge-an"));
    }

    spaeter(ms, tu) {
        const uhr = this.timer.setTimeout(() => {
            this.uhren.delete(uhr);
            tu();
        }, ms);
        this.uhren.add(uhr);
    }

    stoppeUhren() {
        this.uhren.forEach(u => this.timer.clearTimeout(u));
        this.uhren.clear();
        this.felder.forEach(f => f.classList.remove("farbfolge-an"));
    }

    phaseText() {
        return this.eigene > 0 ? `Geschafft: ${this.eigene}` : "Farbfolge";
    }

    zeigeErgebnis(artInfo) {
        this.halte();
        this.hinweis.textContent = `Vorbei! ${laengeText(artInfo?.ownLength ?? 0)}.`;
    }

    zeigeEnde(artInfo) {
        this.halte();
        this.hinweis.textContent = endeText(artInfo);
    }

    raeume() {
        this.stoppeUhren();
        this.spieltVor = false;
        this.brett.hidden = true;
    }
}
