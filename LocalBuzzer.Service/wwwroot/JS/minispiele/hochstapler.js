// Minispiel Hochstapler (M53): Phase 1 - alle sehen denselben Begriff, nur der Hochstapler nicht; geredet wird am Tisch, am
// Telefon tippt man "bereit". Phase 2 - wer ist es? Wer es ist, weiss vor dem Ende nur sein eigenes Telefon. Beide Rollen sehen
// gleich aus, damit ein Blick auf die Farben des Nachbarn nichts verraet.

import { Namenswahl, Partymodul } from "./partymodul.js";

export function rollenText(artInfo) {
    if (artInfo?.isImpostor) return "Du bist der Hochstapler!";
    return artInfo?.term ?? "…";
}

function auftragText(artInfo) {
    if (artInfo?.isImpostor) return "Alle anderen kennen den Begriff. Rede mit, als wüsstest du ihn.";
    if (artInfo?.term) return "Einer kennt den Begriff nicht. Sag reihum ein Wort dazu – nicht zu deutlich.";
    return "";
}

// Nach der Wahl, aus Sicht dieses Telefons - nie allein ueber Farbe.
export function endeText(artInfo) {
    if (!artInfo?.impostorName) return "Das Minispiel ist vorbei.";
    const begriff = `Der Begriff war „${artInfo.solution}“.`;

    if (artInfo.isImpostor) return artInfo.isWinner ? `✓ Du bist davongekommen! ${begriff}`
        : artInfo.caught ? `✗ Sie haben dich entlarvt. ${begriff}` : `Niemand hat abgestimmt. ${begriff}`;

    const wer = `Es war ${artInfo.impostorName}. ${begriff}`;
    if (artInfo.isWinner) return `✓ Richtig erkannt! ${wer}`;
    return artInfo.ownSuspect ? `✗ Daneben. ${wer}` : wer;
}

export class HochstaplerModul extends Partymodul {
    baue(inhalt) {
        const rolle = document.createElement("p");
        rolle.className = "party-gross";

        const auftrag = document.createElement("p");
        auftrag.className = "party-text";

        const bereitTaste = document.createElement("button");
        bereitTaste.type = "button";
        bereitTaste.className = "party-taste party-haupt";
        bereitTaste.textContent = "✓ Bereit zum Abstimmen";
        bereitTaste.addEventListener("click", () => this.gib({ ready: true }));

        const namen = document.createElement("div");
        namen.className = "party-liste";

        inhalt.append(rolle, auftrag, bereitTaste, namen);
        Object.assign(this, { rolle, auftrag, bereitTaste, namen, wahl: new Namenswahl(namen) });
    }

    beginne(artInfo) {
        this.stufe = artInfo?.stage ?? 0;
        this.bereitTaste.hidden = this.stufe !== 1;
        this.hinweis.textContent = this.stufe === 1
            ? "Tippe auf „Bereit“, wenn genug geredet ist."
            : "Wer ist der Hochstapler? Tippe auf den Namen.";
    }

    zeige(artInfo) {
        this.stelleUhr(artInfo?.remainingMs, artInfo?.durationSeconds);
        if (this.stufe === 1) this.zeigeRolle(artInfo);
        if (this.stufe === 2) this.wahl.zeige(artInfo?.candidates, (id) => this.gib({ suspect: id }));
    }

    zeigeRolle(artInfo) {
        this.rolle.textContent = rollenText(artInfo);
        this.auftrag.textContent = auftragText(artInfo);
    }

    phaseText() {
        return this.stufe === 2 ? "Phase 2: abstimmen" : "Phase 1: reden";
    }

    // Bereit, abgestimmt oder Phase vorbei. Der Begriff bleibt waehrend des Redens stehen.
    zeigeErgebnis(artInfo) {
        this.halte();
        if (artInfo?.stage === 1) {
            this.zeigeRolle(artInfo);
            this.hinweis.textContent = "Gleich wird abgestimmt.";
            return;
        }
        this.hinweis.textContent = artInfo?.ownSuspect ? `Dein Verdacht: ${artInfo.ownSuspect}` : "";
    }

    zeigeEnde(artInfo) {
        this.halte();
        this.hinweis.textContent = endeText(artInfo);
    }

    raeume() {
        this.rolle.textContent = "";
        this.auftrag.textContent = "";
        this.bereitTaste.hidden = true;
        this.wahl.leere();
    }
}
