// Die Ansicht der Zuschauer (E07): ohne Spielerplatz verbunden, bei Multiple Choice eine Stimme. Kein Name, keine
// Bestaetigung am Laptop. Die Kennung denkt sich das Telefon aus; sie haelt nur die eigene Stimme beim Wiederverbinden.

import { dom, showError, getErrMsg, toast, nextRetryDelay, setConnectionIndicator } from "./helpers.js";
import { setzeStil } from "./bewegung.js";
import { baueErgebnis } from "./publikum.js";

export const ZUSCHAUER_KEY = "quizzerZuschauer";

export const Texte = Object.freeze({
    name: "Zuschauer",
    warten: "Du schaust zu. Bei Fragen mit Auswahl kannst du hier abstimmen.",
    frage: "Was meinst du?",
    umstimmen: "Du kannst dich noch umentscheiden, bis die Runde zu ist.",
    zu: "So hat das Publikum gestimmt:",
    zuOhneStimmen: "Die Abstimmung ist zu – niemand hat abgestimmt.",
    verworfen: "Stimme nicht angenommen – bitte gleich noch einmal.",
    mitspielen: "Doch mitspielen"
});

export function istZuschauer(search) {
    return new URLSearchParams(search).get("zuschauer") === "1";
}

// crypto.randomUUID gibt es nur ueber https - der Buzzer laeuft ueber http.
export function neueKennung() {
    const b = crypto.getRandomValues(new Uint8Array(16));
    const hex = [...b].map(x => x.toString(16).padStart(2, "0")).join("");
    return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

// Ohne nutzbaren Speicher (privater Modus) gilt die Kennung nur bis zum Neuladen.
export function kennung(speicher) {
    try {
        const alte = speicher.getItem(ZUSCHAUER_KEY);
        if (alte) return alte;

        const neue = neueKennung();
        speicher.setItem(ZUSCHAUER_KEY, neue);
        return neue;
    } catch {
        return neueKennung();
    }
}

export class ZuschauerAnsicht {
    constructor(host, stimme, mitspielen) {
        this.host = host;
        this.stimme = stimme;
        this.mitspielen = mitspielen;
        this.stand = null;
        this.unterwegs = false;
        this.getrennt = false;
    }

    zeige(stand) {
        this.stand = stand;
        this.host.innerHTML = "";

        const root = document.createElement("div");
        root.className = "layout layout-zuschauer";

        const tasten = Object.entries(stand?.options ?? {})
            .sort(([a], [b]) => a.localeCompare(b, undefined, { numeric: true, sensitivity: "base" }));

        if (tasten.length === 0) {
            this.zeigeWarten(root);
        } else if (stand.open) {
            this.zeigeWahl(root, tasten);
        } else {
            this.zeigeErgebnis(root);
        }

        this.host.appendChild(root);
    }

    zeigeWarten(root) {
        root.append(this.text(Texte.warten));

        const knopf = document.createElement("button");
        knopf.type = "button";
        knopf.className = "zuschauer-mitspielen";
        knopf.textContent = Texte.mitspielen;
        knopf.addEventListener("click", () => this.mitspielen());
        root.append(knopf);
    }

    zeigeWahl(root, tasten) {
        const eigene = this.stand.ownKey ?? null;
        root.append(this.text(eigene ? `Deine Stimme: ${eigene}. ${Texte.umstimmen}` : Texte.frage));

        for (const [key, text] of tasten) {
            const knopf = document.createElement("button");
            knopf.type = "button";
            knopf.className = "zuschauer-taste";
            knopf.dataset.key = key;
            knopf.textContent = this.stand.showDesignations && text ? `${key}: ${text}` : key;
            knopf.classList.toggle("zuschauer-gewaehlt", key === eigene);
            knopf.setAttribute("aria-pressed", String(key === eigene));
            knopf.disabled = this.unterwegs || this.getrennt;
            knopf.addEventListener("click", () => this.waehle(key));
            root.append(knopf);
        }
    }

    zeigeErgebnis(root) {
        const rows = this.stand.results ?? [];

        if (rows.length === 0) {
            root.append(this.text(Texte.zuOhneStimmen));
            return;
        }

        root.append(this.text(Texte.zu), baueErgebnis(rows));
        if (this.stand.ownKey) root.append(this.text(`Deine Stimme: ${this.stand.ownKey}`));
    }

    text(satz) {
        const absatz = document.createElement("p");
        absatz.className = "zuschauer-text";
        absatz.setAttribute("aria-live", "polite");
        absatz.textContent = satz;
        return absatz;
    }

    // Der Server schickt den Stand, bevor der Aufruf zurueckkommt - gezeigt wird die Stimme, die er zaehlt.
    async waehle(key) {
        if (this.unterwegs || this.getrennt || !this.stand?.open || key === this.stand.ownKey) return;

        const runde = this.stand.resetCount;
        this.unterwegs = true;
        this.zeige(this.stand);

        try {
            await this.stimme({ key, resetCount: runde });
            if (this.stand.open && this.stand.ownKey !== key) toast("warning", Texte.verworfen);
        } catch (e) {
            toast("error", getErrMsg(e));
        } finally {
            this.unterwegs = false;
            this.zeige(this.stand);
        }
    }

    // Ohne Verbindung nichts anbieten, was nicht ankaeme.
    setzeGetrennt(getrennt) {
        this.getrennt = getrennt;
        if (this.stand) this.zeige(this.stand);
    }
}

function zeigeEnde(text) {
    setConnectionIndicator("disconnected");
    dom.status.textContent = "Nicht verbunden";
    dom.host.innerHTML = "";

    const root = document.createElement("div");
    root.className = "layout layout-notice";

    const satz = document.createElement("p");
    satz.className = "notice-text";
    satz.textContent = text;

    const knopf = document.createElement("button");
    knopf.type = "button";
    knopf.className = "notice-btn";
    knopf.textContent = "Neu verbinden";
    knopf.addEventListener("click", () => location.reload());

    root.append(satz, knopf);
    dom.host.appendChild(root);
}

export async function starteZuschauer() {
    dom.name.textContent = Texte.name;

    const conn = new signalR.HubConnectionBuilder()
        .withUrl(`/zuschauer?kennung=${encodeURIComponent(kennung(window.localStorage))}`)
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: nextRetryDelay })
        .build();

    const ansicht = new ZuschauerAnsicht(dom.host, (stimme) => conn.invoke("Vote", stimme), () => location.replace("/?join=1"));
    let abgeloest = false;
    let beendet = false;

    const verbunden = () => {
        beendet = false;
        showError("");
        setConnectionIndicator("connected");
        dom.status.textContent = "Du schaust zu";
        ansicht.setzeGetrennt(false);
    };

    conn.on("SpectatorState", (stand) => {
        setzeStil(stand.animationScheme);
        ansicht.zeige(stand);
    });

    conn.on("Replaced", async (text) => {
        abgeloest = true;
        zeigeEnde(text);
        await conn.stop();
    });

    conn.on("ServerEnds", () => { beendet = true; });

    conn.onreconnecting(() => {
        setConnectionIndicator(beendet ? "disconnected" : "reconnecting");
        dom.status.textContent = beendet ? "Buzzer aus – geht es weiter, bist du wieder dabei" : "Verbindung verloren – verbinde neu …";
        ansicht.setzeGetrennt(true);
    });

    conn.onreconnected(verbunden);

    conn.onclose((fehler) => {
        if (!abgeloest) zeigeEnde(fehler ? getErrMsg(fehler) : "Verbindung geschlossen.");
    });

    try {
        await conn.start();
        verbunden();
    } catch (e) {
        zeigeEnde(getErrMsg(e));
    }
}
