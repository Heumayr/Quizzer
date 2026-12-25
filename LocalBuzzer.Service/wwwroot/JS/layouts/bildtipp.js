// „Wo ist das?" (M54): auf ein Bild tippen und einen Punkt setzen. Der Punkt gilt als Anteil von Breite und
// Höhe - jedes Telefon zeigt das Bild anders groß. Gegenstück am Server: Bildpunkt.Lies.

export const PIN = "pin";

const SCHRITT = 0.02;
const TASTEN = { ArrowLeft: [-SCHRITT, 0], ArrowRight: [SCHRITT, 0], ArrowUp: [0, -SCHRITT], ArrowDown: [0, SCHRITT] };

const begrenze = (zahl) => Math.min(1, Math.max(0, zahl));

export class Bildtipp {
    constructor() {
        this.adresse = null;
        this.punkt = null;
        this.gesperrt = true;

        this.element = document.createElement("div");
        this.element.className = "bildtipp";
        this.element.hidden = true;

        this.flaeche = document.createElement("div");
        this.flaeche.className = "bildtipp-flaeche";
        this.flaeche.tabIndex = 0;
        this.flaeche.setAttribute("role", "application");

        this.bild = document.createElement("img");
        this.bild.className = "bildtipp-bild";
        this.bild.setAttribute("alt", "Bild zur Frage");
        this.bild.setAttribute("draggable", "false");

        this.marke = document.createElement("div");
        this.marke.className = "bildtipp-marke";
        this.marke.hidden = true;

        this.fehler = document.createElement("button");
        this.fehler.type = "button";
        this.fehler.className = "bildtipp-fehler";
        this.fehler.textContent = "Das Bild lädt nicht – hier tippen und noch einmal versuchen";
        this.fehler.hidden = true;

        this.flaeche.append(this.bild, this.marke);
        this.element.append(this.flaeche, this.fehler);

        this.flaeche.addEventListener("click", (e) => this.tippe(e));
        this.flaeche.addEventListener("keydown", (e) => this.taste(e));
        this.bild.addEventListener("error", () => { this.fehler.hidden = !this.aktiv; });
        this.bild.addEventListener("load", () => { this.fehler.hidden = true; });
        this.fehler.addEventListener("click", () => this.lade());
    }

    get aktiv() { return this.adresse !== null; }

    // Immer mit Punkt als Dezimalzeichen, wie der Server es liest.
    get wert() {
        return this.punkt ? `${this.punkt.x.toFixed(4)};${this.punkt.y.toFixed(4)}` : "";
    }

    zeige(adresse, beschriftung) {
        const neu = adresse ?? null;
        this.setze(null);
        this.element.hidden = neu === null;
        this.flaeche.setAttribute("aria-label", `${beschriftung}. Pfeiltasten verschieben den Punkt.`);

        if (neu === this.adresse) return;
        this.adresse = neu;
        this.fehler.hidden = true;
        if (neu) this.lade();
        else this.bild.removeAttribute("src");
    }

    lade() {
        this.fehler.hidden = true;
        this.bild.setAttribute("src", this.adresse);
    }

    sperre(gesperrt) {
        this.gesperrt = !!gesperrt;
        this.flaeche.classList.toggle("gesperrt", this.gesperrt);
    }

    tippe(ereignis) {
        if (this.gesperrt) return;

        const rahmen = this.bild.getBoundingClientRect();
        if (!rahmen.width || !rahmen.height) return; // noch nicht geladen

        this.setze({
            x: begrenze((ereignis.clientX - rahmen.left) / rahmen.width),
            y: begrenze((ereignis.clientY - rahmen.top) / rahmen.height)
        });
    }

    taste(ereignis) {
        const weg = TASTEN[ereignis.key];
        if (!weg || this.gesperrt) return;

        ereignis.preventDefault();
        const von = this.punkt ?? { x: 0.5, y: 0.5 };
        this.setze({ x: begrenze(von.x + weg[0]), y: begrenze(von.y + weg[1]) });
    }

    setze(punkt) {
        this.punkt = punkt;
        this.marke.hidden = punkt === null;
        if (!punkt) return;

        this.marke.style.left = `${punkt.x * 100}%`;
        this.marke.style.top = `${punkt.y * 100}%`;
    }
}
