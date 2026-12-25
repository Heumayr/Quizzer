// Was Hochstapler, Wer von uns?, der Vergleich und die Farbfolge gemeinsam haben (M53): Kopfzeile mit Restzeit, Hinweis,
// genau eine Abgabe auf einmal und das Aufraeumen. Eine Art baut in baue() ihr Feld und zeigt in zeige() ihren Stand.

// Nicht wartend bleiben, wenn die Antwort des Servers ausbleibt - dann darf man erneut senden.
const WARTEZEIT_MS = 3000;
const TAKT_MS = 250;

export function restText(ms) {
    return `Noch ${Math.max(0, Math.ceil(ms / 1000))} s`;
}

export class Partymodul {
    constructor({ timer, now } = {}) {
        this.timer = timer ?? { setTimeout: (f, ms) => setTimeout(f, ms), clearTimeout: (h) => clearTimeout(h) };
        this.now = now ?? (() => performance.now());
        this.senden = null;
        this.locked = true;
        this.wartet = false;
        this.ende = 0;
        this.uhr = null;
        this.warteUhr = null;
    }

    mount(feld) {
        const inhalt = document.createElement("div");
        inhalt.className = "party-inhalt";

        const stand = document.createElement("p");
        stand.className = "party-stand";

        const hinweis = document.createElement("p");
        hinweis.className = "party-hinweis";
        hinweis.setAttribute("aria-live", "polite");

        Object.assign(this, { inhalt, stand, hinweis });
        inhalt.append(stand);
        this.baue(inhalt);
        inhalt.append(hinweis);
        feld.appendChild(inhalt);
        this.leeren();
    }

    // --- Was jede Art selbst sagt ---
    baue() { }
    beginne() { }
    zeige() { }
    raeume() { }
    phaseText() { return ""; }

    starte(artInfo, senden) {
        this.senden = senden;
        this.beginne(artInfo);
        this.uebernimm(artInfo);
        this.ticke();
    }

    aktualisiere(artInfo) {
        if (!this.senden) return;
        this.uebernimm(artInfo);
    }

    uebernimm(artInfo) {
        this.zeige(artInfo);
        this.warte(false);
        this.zeigeStand();
    }

    stelleUhr(restMs, dauerSekunden) {
        this.ende = this.now() + (restMs ?? (dauerSekunden ?? 0) * 1000);
    }

    // Erst sperren, dann senden - ein zweiter Tipp darf dieselbe Abgabe nicht noch einmal schicken.
    async gib(payload) {
        if (!this.bereit()) return;

        this.warte(true);
        try {
            await this.senden(payload);
        } catch {
            // Gemeldet hat es index.js.
        }
    }

    bereit() {
        return !!this.senden && !this.locked && !this.wartet && this.rest() > 0;
    }

    warte(an) {
        this.wartet = an;
        if (this.warteUhr != null) this.timer.clearTimeout(this.warteUhr);
        this.warteUhr = an ? this.timer.setTimeout(() => this.antwortBlieb(), WARTEZEIT_MS) : null;
    }

    antwortBlieb() {
        this.warte(false);
    }

    rest() {
        return Math.max(0, this.ende - this.now());
    }

    ticke() {
        this.zeigeStand();
        if (this.rest() <= 0) {
            this.uhr = null;
            this.hinweis.textContent = "Die Zeit ist um.";
            return;
        }
        this.uhr = this.timer.setTimeout(() => this.ticke(), TAKT_MS);
    }

    zeigeStand() {
        this.stand.textContent = [this.phaseText(), restText(this.rest())].filter(t => t).join(" · ");
    }

    halte() {
        this.senden = null;
        this.warte(false);
        if (this.uhr != null) this.timer.clearTimeout(this.uhr);
        this.uhr = null;
        this.stand.textContent = "";
        this.raeume();
    }

    leeren() {
        this.halte();
        this.hinweis.textContent = "Gleich geht es los";
    }

    setLocked(locked) {
        this.locked = !!locked;
    }

    dispose() {
        if (this.inhalt) this.leeren();
    }
}

// Je Mitspieler eine Taste mit seinem Namen; ein Tipp ruft beiWahl(id). Einmal gebaut bleiben die Tasten stehen - ein neuer
// Stand darf sie nicht unter dem Finger austauschen.
export class Namenswahl {
    constructor(host) {
        this.host = host;
    }

    zeige(kandidaten, beiWahl) {
        if (this.host.children.length > 0) return;

        for (const spieler of kandidaten ?? []) {
            const taste = document.createElement("button");
            taste.type = "button";
            taste.className = "party-taste";
            taste.textContent = spieler.name;
            taste.addEventListener("click", () => beiWahl(spieler.id));
            this.host.appendChild(taste);
        }
    }

    leere() {
        this.host.innerHTML = "";
    }
}
