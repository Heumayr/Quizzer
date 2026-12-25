// Minispiel Wer von uns? (M53): zuerst schreibt jeder etwas ueber sich, danach raten alle Angabe fuer Angabe, von wem sie ist.
// Den Autor nennt der Server erst nach der Runde; nur sein eigenes Telefon weiss es und tippt zur Tarnung mit. Der eigene Text
// bleibt nirgends am Telefon stehen - nach dem Abgeben ist das Feld leer.

import { Namenswahl, Partymodul } from "./partymodul.js";

// Ab so vielen Zeichen wird die Angabe kleiner, damit die Namen auf den Schirm passen.
const LANG_AB = 60;
const MAX_ZEICHEN = 120;

// Nach der Runde, aus Sicht dieses Telefons - nie allein ueber Farbe.
export function ergebnisText(artInfo) {
    if (!artInfo?.authorName) return artInfo?.ownGuess ? `Dein Tipp: ${artInfo.ownGuess}` : "";
    if (artInfo.isOwn) return artInfo.unrecognized ? "✓ Das warst du – und niemand hat dich erkannt!" : "Das warst du.";
    if (artInfo.ownRight) return `✓ Richtig! Das war ${artInfo.authorName}.`;
    return artInfo.ownGuess ? `✗ Daneben. Das war ${artInfo.authorName}.` : `Das war ${artInfo.authorName}.`;
}

export class WerVonUnsModul extends Partymodul {
    baue(inhalt) {
        const eingabe = document.createElement("textarea");
        eingabe.className = "party-eingabe";
        eingabe.value = "";
        eingabe.setAttribute("rows", "3");
        eingabe.setAttribute("aria-label", "Etwas über dich");
        eingabe.setAttribute("placeholder", "z. B. „Ich war schon einmal im Fernsehen“");
        eingabe.setAttribute("autocomplete", "off");
        eingabe.setAttribute("maxlength", String(MAX_ZEICHEN));

        const abgeben = document.createElement("button");
        abgeben.type = "button";
        abgeben.className = "party-taste party-haupt";
        abgeben.textContent = "✓ Abgeben";
        abgeben.addEventListener("click", () => this.sendeAngabe());

        const angabe = document.createElement("p");
        angabe.className = "party-gross";

        const namen = document.createElement("div");
        namen.className = "party-liste";

        inhalt.append(eingabe, abgeben, angabe, namen);
        Object.assign(this, { eingabe, abgeben, angabe, namen, wahl: new Namenswahl(namen) });
    }

    beginne(artInfo) {
        this.stufe = artInfo?.stage ?? 0;
        this.eingabe.value = "";
        this.eingabe.hidden = this.abgeben.hidden = this.stufe !== 1;
        this.hinweis.textContent = this.stufe === 1
            ? "Verrate etwas über dich, das die anderen überrascht. Alle werden es lesen; nach dem Spiel wird es gelöscht."
            : "Von wem ist das? Tippe auf den Namen.";
    }

    zeige(artInfo) {
        this.stelleUhr(artInfo?.remainingMs, artInfo?.durationSeconds);
        if (this.stufe !== 2) return;

        this.zeigeAngabe(artInfo?.statement, "…");
        if (artInfo?.isOwn) this.hinweis.textContent = "Das bist du! Tippe zur Tarnung auf irgendjemanden.";
        this.wahl.zeige(artInfo?.candidates, (id) => this.gib({ guess: id }));
    }

    async sendeAngabe() {
        const text = String(this.eingabe.value ?? "").trim();
        if (this.stufe !== 1 || text === "") return;
        await this.gib({ statement: text.slice(0, MAX_ZEICHEN) });
    }

    phaseText() {
        return this.stufe === 2 ? "Wer von uns?" : "Etwas über dich";
    }

    zeigeErgebnis(artInfo) {
        this.halte();
        if (artInfo?.stage === 1) {
            this.hinweis.textContent = "Gleich wird geraten.";
            return;
        }
        this.zeigeAngabe(artInfo?.statement, "");
        this.hinweis.textContent = ergebnisText(artInfo);
    }

    zeigeEnde(artInfo) {
        this.zeigeErgebnis({ ...artInfo, stage: 2 });
    }

    raeume() {
        this.eingabe.value = "";
        this.eingabe.hidden = this.abgeben.hidden = true;
        this.angabe.textContent = "";
        this.wahl.leere();
    }
    zeigeAngabe(text, sonst) {
        this.angabe.textContent = text ? `„${text}“` : sonst;
        this.angabe.classList.toggle("party-lang", (text ?? "").length > LANG_AB);
    }

}
