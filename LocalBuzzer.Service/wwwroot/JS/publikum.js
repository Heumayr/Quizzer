// Das Publikum (E07): die Karte fuer einen Spieler mit eingeloestem Publikumsjoker, und die Ergebniszeilen, die auch die
// Zuschauer nach dem Schliessen sehen. Der Server entscheidet, wer nachsehen darf - hier wird nur gezeigt.

export const FRAGEN_TEXT = "Publikum ansehen (einmal)";

// Eine Zeile je Antwort: Taste, Balken, Anteil und Stimmen - nie nur der Balken.
export function ergebnisText(row) {
    return `${row.key}: ${row.percent} % (${row.votes})`;
}

export function baueErgebnis(rows) {
    const liste = document.createElement("div");
    liste.className = "publikum-ergebnis";

    for (const row of rows ?? []) {
        const zeile = document.createElement("div");
        zeile.className = "publikum-zeile";

        const balken = document.createElement("span");
        balken.className = "publikum-balken";
        balken.style.setProperty("--anteil", `${row.percent}%`);
        balken.setAttribute("aria-hidden", "true");

        const text = document.createElement("span");
        text.className = "publikum-anteil";
        text.textContent = ergebnisText(row);

        zeile.append(balken, text);
        liste.append(zeile);
    }

    return liste;
}

export function standText(audience) {
    if (!audience) return "";
    if (audience.looked) return "So stimmte das Publikum, als du nachgesehen hast:";
    if (!audience.of) return "Publikumsjoker: gerade schaut niemand zu.";

    return `Publikumsjoker: ${audience.voted} von ${audience.of} Zuschauern haben abgestimmt`;
}

export class PublikumsKarte {
    constructor(ziel, ansehen) {
        this.ziel = ziel;
        this.ansehen = ansehen;
        this.unterwegs = false;
        this.audience = null;
    }

    zeige(audience) {
        this.audience = audience ?? null;
        if (!this.ziel) return;

        this.ziel.innerHTML = "";
        this.ziel.hidden = !audience;
        if (!audience) return;

        const stand = document.createElement("p");
        stand.className = "publikum-stand";
        stand.textContent = standText(audience);
        this.ziel.append(stand);

        if (audience.looked) {
            this.ziel.append(baueErgebnis(audience.rows));
            return;
        }

        const knopf = document.createElement("button");
        knopf.type = "button";
        knopf.className = "publikum-knopf";
        knopf.textContent = FRAGEN_TEXT;
        knopf.disabled = !audience.canLook || this.unterwegs;
        knopf.addEventListener("click", () => this.frage());
        this.ziel.append(knopf);
    }

    async frage() {
        if (this.unterwegs || !this.audience?.canLook) return;

        this.unterwegs = true;

        try {
            await this.ansehen();
        } catch {
            // Gemeldet hat es index.js; der Knopf geht wieder auf.
        } finally {
            this.unterwegs = false;
            this.zeige(this.audience);
        }
    }
}
