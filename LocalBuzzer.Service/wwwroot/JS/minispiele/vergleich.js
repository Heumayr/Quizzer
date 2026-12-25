// Minispiel Hoeher oder tiefer (M53): ein Wert steht offen da, vom naechsten nur der Name - hoeher oder tiefer? Den Wert kennt bis
// zum Ende der Runde nur der Server. Wer falsch liegt oder nichts tippt, schaut ab der naechsten Runde zu.

import { Partymodul } from "./partymodul.js";

export function wahlText(hoeher) {
    return hoeher ? "▲ Höher" : "▼ Tiefer";
}

// Nach der Runde, aus Sicht dieses Telefons - nie allein ueber Farbe.
export function ergebnisText(artInfo) {
    if (artInfo?.ownCorrect === true) return "✓ Richtig – du bist weiter dabei!";
    if (artInfo?.ownCorrect === false) return "✗ Falsch – du bist raus.";
    return artInfo?.stillIn ? "" : "Du bist raus.";
}

export function endeText(artInfo) {
    const namen = artInfo?.winnerNames ?? [];

    if (artInfo?.isWinner) return namen.length > 1 ? "🏆 Ihr seid am weitesten gekommen!" : "🏆 Du bist am weitesten gekommen!";
    return namen.length > 0 ? `Am weitesten kam: ${namen.join(", ")}` : "Niemand hat eine Runde geschafft.";
}

export class VergleichModul extends Partymodul {
    baue(inhalt) {
        const offen = document.createElement("p");
        offen.className = "party-gross vergleich-offen";

        const frage = document.createElement("p");
        frage.className = "party-text vergleich-frage";

        const tasten = document.createElement("div");
        tasten.className = "vergleich-tasten";
        for (const hoeher of [true, false]) {
            const taste = document.createElement("button");
            taste.type = "button";
            taste.className = "party-taste vergleich-taste";
            taste.textContent = wahlText(hoeher);
            taste.addEventListener("click", () => this.gib({ higher: hoeher }));
            tasten.appendChild(taste);
        }

        inhalt.append(offen, frage, tasten);
        Object.assign(this, { offen, frage, tasten });
    }

    beginne() {
        this.tasten.hidden = false;
        this.hinweis.textContent = "Wer falsch liegt oder nichts tippt, ist raus.";
    }

    zeige(artInfo) {
        this.stelleUhr(artInfo?.remainingMs, artInfo?.durationSeconds);
        this.zeigeWerte(artInfo);
    }

    zeigeWerte(artInfo) {
        this.offen.textContent = artInfo?.currentName ? `${artInfo.currentName}: ${artInfo.currentValue}` : "…";
        this.frage.textContent = !artInfo?.nextName ? ""
            : artInfo.nextValue ? `${artInfo.nextName}: ${artInfo.nextValue}`
            : `Ist ${artInfo.nextName} höher oder tiefer?`;
    }

    // Abgegeben oder Runde vorbei.
    zeigeErgebnis(artInfo) {
        this.halte();
        this.zeigeWerte(artInfo);
        this.hinweis.textContent = artInfo?.nextValue ? ergebnisText(artInfo)
            : artInfo?.ownHigher != null ? `Gewählt: ${wahlText(artInfo.ownHigher)}` : "";
    }

    zeigeEnde(artInfo) {
        this.zeigeErgebnis(artInfo);
        this.hinweis.textContent = endeText(artInfo);
    }

    raeume() {
        this.offen.textContent = "";
        this.frage.textContent = "";
        this.tasten.hidden = true;
    }
}
