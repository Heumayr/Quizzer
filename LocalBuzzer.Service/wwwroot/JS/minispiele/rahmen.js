import { grosseZahl, konfetti } from "../bewegung.js";
import { MinigameKinds, MinigamePhases, SpecialRules, PrePhases } from "../constants.js";
import { ReaktionModul } from "./reaktion.js";
import { TippsprintModul } from "./tippsprint.js";
import { StoppuhrModul } from "./stoppuhr.js";
import { DuellModul } from "./duell.js";
import { RaeuberModul } from "./raeuber.js";
import { TeilenModul } from "./teilen.js";
import { ZockerModul } from "./zocker.js";
import { GluecksradModul } from "./gluecksrad.js";
import { KopfrechnenModul } from "./kopfrechnen.js";
import { MemoryModul } from "./memory.js";
import { BlitzrundeModul } from "./blitzrunde.js";
import { BuchstabensalatModul } from "./buchstabensalat.js";
import { ErklaerbaerModul } from "./baer.js";
import { BluffModul } from "./bluff.js";
import { KartoffelModul } from "./kartoffel.js";
import { TauziehenModul } from "./tauziehen.js";
import { StellvertreterModul } from "./stellvertreter.js";
import { StaffelModul } from "./staffel.js";
import { MalerModul } from "./maler.js";
import { HochstaplerModul } from "./hochstapler.js";
import { WerVonUnsModul } from "./wervonuns.js";
import { VergleichModul } from "./vergleich.js";
import { FarbfolgeModul } from "./farbfolge.js";
import { EinsatzModul } from "../sonderregeln/einsatz.js";
import { RisikoModul } from "../sonderregeln/risiko.js";
import { AuktionModul } from "../sonderregeln/auktion.js";
import { WahlModul } from "../sonderregeln/wahl.js";
import { FinaleModul } from "../sonderregeln/finale.js";
import { JokerModul } from "../joker/joker.js";

// Der Rahmen der Minispiele am Telefon (M35 B3): Ueberschrift, Runde n von m, Warten,
// Countdown und Ergebnis. Was eine Art ausmacht, steckt in ihrem Modul unter minispiele/.
// Abgegeben wird ueber den einen Hub-Eingang SpielAktion: { kind, specialRule, prePhase, durchgang, payload }.
// Die Vorphase einer Sonderregel (M35 C3) laeuft im selben Rahmen, ihr Modul liegt unter sonderregeln/;
// ebenso die Joker-Runde (M35 C7b) unter joker/.

const MODULE = new Map([
    [MinigameKinds.Reaction, (optionen) => new ReaktionModul(optionen)],
    [MinigameKinds.TapSprint, (optionen) => new TippsprintModul(optionen)],
    [MinigameKinds.Stopwatch, (optionen) => new StoppuhrModul(optionen)],
    [MinigameKinds.Duel, (optionen) => new DuellModul(optionen)],
    [MinigameKinds.RobberAndGuard, () => new RaeuberModul()],
    [MinigameKinds.ShareOrTake, () => new TeilenModul()],
    [MinigameKinds.Crash, () => new ZockerModul()],
    [MinigameKinds.WheelOfFortune, () => new GluecksradModul()],
    [MinigameKinds.MentalArithmetic, (optionen) => new KopfrechnenModul(optionen)],
    [MinigameKinds.Memory, (optionen) => new MemoryModul(optionen)],
    [MinigameKinds.LightningRound, (optionen) => new BlitzrundeModul(optionen)],
    [MinigameKinds.WordScramble, (optionen) => new BuchstabensalatModul(optionen)],
    [MinigameKinds.ExplainIt, (optionen) => new ErklaerbaerModul(optionen)],
    [MinigameKinds.Bluff, (optionen) => new BluffModul(optionen)],
    [MinigameKinds.HotPotato, (optionen) => new KartoffelModul(optionen)],
    [MinigameKinds.TugOfWar, (optionen) => new TauziehenModul(optionen)],
    [MinigameKinds.ProxyDuel, (optionen) => new StellvertreterModul(optionen)],
    [MinigameKinds.Relay, (optionen) => new StaffelModul(optionen)],
    [MinigameKinds.Drawing, (optionen) => new MalerModul(optionen)],
    [MinigameKinds.Impostor, (optionen) => new HochstaplerModul(optionen)],
    [MinigameKinds.WhoAmongUs, (optionen) => new WerVonUnsModul(optionen)],
    [MinigameKinds.HigherLower, (optionen) => new VergleichModul(optionen)],
    [MinigameKinds.ColorSequence, (optionen) => new FarbfolgeModul(optionen)]
]);

const SONDERREGELN = new Map([
    [SpecialRules.Stake, () => new EinsatzModul()],
    [SpecialRules.Risk, () => new RisikoModul()],
    [SpecialRules.Auction, () => new AuktionModul()],
    [SpecialRules.Bet, () => new WahlModul()],
    [SpecialRules.Expert, () => new WahlModul()],
    [SpecialRules.Alliance, () => new WahlModul()],
    [SpecialRules.Final, () => new FinaleModul()]
]);

export function rundenText(serverInfo) {
    const gesamt = serverInfo?.totalRounds ?? 0;
    const runde = serverInfo?.currentRound ?? 0;

    if (gesamt <= 0) return "";
    return runde > 0 ? `Runde ${runde} von ${gesamt}` : `${gesamt} ${gesamt === 1 ? "Runde" : "Runden"}`;
}

// Sonderregel oder Joker-Runde: die Vorphase vor einer gewoehnlichen Frage, keine Minispiel-Runde.
export function vorDerFrage(serverInfo) {
    return !!serverInfo.specialRule || serverInfo.prePhase === PrePhases.Joker;
}

export class MinigameLayout {
    constructor(actions, optionen = {}) {
        this.actions = actions;
        this.timer = optionen.timer ?? { setTimeout: (f, ms) => setTimeout(f, ms), clearTimeout: (h) => clearTimeout(h) };
        this.now = optionen.now;
        this.module = optionen.module ?? MODULE;
        this.sonderregeln = optionen.sonderregeln ?? SONDERREGELN;
        this.joker = optionen.joker ?? (() => new JokerModul());
        this.root = null;
        this.titel = null;
        this.runde = null;
        this.status = null;
        this.feld = null;
        this.modul = null;
        this.modulArt = null;
        this.signatur = "";
        this.countdownUhr = null;
        this.artInfo = null;
        this.locked = true;
    }

    render(host, context) {
        const root = document.createElement("div");
        root.className = "layout layout-minispiel";

        const titel = document.createElement("h2");
        titel.className = "minispiel-titel";

        const runde = document.createElement("div");
        runde.className = "minispiel-runde";

        const status = document.createElement("p");
        status.className = "minispiel-status";
        status.setAttribute("aria-live", "polite");

        const feld = document.createElement("div");
        feld.className = "minispiel-feld";

        root.append(titel, runde, status, feld);
        host.appendChild(root);

        // Dasselbe Objekt rendert bei jedem Layoutwechsel neu - der alte Stand gilt nicht mehr.
        Object.assign(this, { root, titel, runde, status, feld, modul: null, modulArt: null, signatur: "" });
        this.update(context);
    }

    update(context) {
        const serverInfo = context?.layoutInfo ?? {};
        const artInfo = serverInfo.kindInfo ?? {};

        // R2-1: der Countdown uebergibt den neuesten Stand der Art, nicht den von seinem Beginn - fuer alle Module.
        // Aufgabe, Aussage oder Begriff schickt der Server erst zum Start (F-M48-01): kommt er nach dem eigenen "Los!",
        // bekommt ihn das Modul ueber aktualisiere und zeigt bis dahin "…".
        this.artInfo = artInfo;

        this.titel.textContent = serverInfo.title || "Minispiel";
        this.runde.textContent = vorDerFrage(serverInfo) ? "Vor der Frage" : rundenText(serverInfo);

        // Neu aufbauen nur, wenn sich Durchgang, Phase, eigene Abgabe oder Sperre aendern - sonst
        // startete ein Update mitten in der Wartezeit die Uhr neu.
        const gesperrt = !!(context?.currentLayoutLocked || context?.allLocked);
        const signatur = [serverInfo.durchgang, serverInfo.phase, context?.resetCount, serverInfo.ownSubmitted, gesperrt].join("|");
        if (signatur === this.signatur) {
            // Mitten in der Runde: neuer Stand nur fuer dieses Telefon (Kopfrechnen, Memory - M35 C5).
            this.modul?.aktualisiere?.(artInfo);
            return;
        }

        // Beim ersten Stand nach dem Aufbau (auch nach dem Wiederverbinden) ist der Sieg keine Neuigkeit mehr.
        if (this.signatur && serverInfo.phase === MinigamePhases.Finished && this.phase !== serverInfo.phase
            && !serverInfo.aborted && artInfo.isWinner) konfetti();

        this.signatur = signatur;
        this.phase = serverInfo.phase;
        this.zeige(serverInfo, artInfo, gesperrt);
    }

    zeige(serverInfo, artInfo, gesperrt) {
        this.stoppeCountdown();
        const modul = this.modulFuer(serverInfo);

        switch (serverInfo.phase) {
            case MinigamePhases.Running:
                if (serverInfo.ownSubmitted) {
                    // Abgegeben, auch nach dem Wiederverbinden: sie kommt zurueck, kein zweiter Versuch.
                    this.status.textContent = "Abgegeben – warte auf die anderen.";
                    modul?.zeigeErgebnis(artInfo);
                } else if (gesperrt) {
                    // Sperre je Spieler bzw. Zuschauer der Art (M35 C2): diese Runde spielen andere.
                    this.status.textContent = serverInfo.watcherText || "Diese Runde spielen andere – du schaust zu.";
                    modul?.leeren();
                } else {
                    this.countdown(serverInfo, artInfo, modul);
                }
                break;

            case MinigamePhases.RoundOver:
                this.status.textContent = `Runde ${serverInfo.currentRound} vorbei – warte auf die nächste.`;
                modul?.zeigeErgebnis(artInfo);
                break;

            case MinigamePhases.Finished:
                this.status.textContent = serverInfo.aborted
                    ? "Der Spielleiter hat das Minispiel beendet."
                    : serverInfo.prePhase === PrePhases.Joker ? "Joker-Runde zu – gleich kommt die Frage."
                    : serverInfo.specialRule ? "Abgegeben ist abgegeben – gleich kommt die Frage." : "Minispiel vorbei.";
                modul?.zeigeEnde(artInfo);
                break;

            default:
                this.status.textContent = serverInfo.rulesText || "Warte auf den Spielleiter – gleich geht es los.";
                modul?.leeren();
        }
    }

    // Zaehlt herunter und uebergibt dann an das Modul - mit dem Durchgang, den das Telefon gesehen hat.
    countdown(serverInfo, artInfo, modul) {
        const kind = serverInfo.kind;
        const specialRule = serverInfo.specialRule ?? SpecialRules.None;
        const prePhase = serverInfo.prePhase ?? PrePhases.None;
        const durchgang = serverInfo.durchgang;
        const senden = (payload) => this.actions.submitAction({ kind, specialRule, prePhase, durchgang, payload });
        // V24: nur, was vom Countdown an der Serveruhr noch bleibt - wer mitten im Durchgang neu verbindet, zaehlt nicht von vorn.
        const ms = Math.max(0, serverInfo.countdownRemainingMs ?? (serverInfo.countdownSeconds ?? 0) * 1000);
        let rest = Math.ceil(ms / 1000);
        const zaehlt = rest > 0;

        const tick = (warte) => {
            if (rest <= 0) {
                this.countdownUhr = null;
                if (zaehlt) grosseZahl("Los!");
                this.status.textContent = specialRule || prePhase ? (serverInfo.rulesText || "Los!") : "Los!";
                modul?.starte(this.artInfo ?? artInfo, senden);
                return;
            }

            this.status.textContent = `Gleich geht es los: ${rest}`;
            grosseZahl(String(rest));
            rest--;
            this.countdownUhr = this.timer.setTimeout(() => tick(1000), warte);
        };

        modul?.leeren();
        tick(ms - (rest - 1) * 1000);
    }

    // Joker-Runde (M35 C7b) und Sonderregel (M35 C3) haben Vorrang vor der Art - ihre Vorphase traegt keine.
    modulFuer(serverInfo) {
        const regel = serverInfo.specialRule ?? SpecialRules.None;
        const joker = serverInfo.prePhase === PrePhases.Joker;
        const schluessel = joker ? "joker" : regel ? `regel-${regel}` : serverInfo.kind;
        if (this.modulArt === schluessel && this.modul) return this.modul;

        this.modul?.dispose?.();
        this.feld.innerHTML = "";
        this.modul = null;
        this.modulArt = schluessel;

        const fabrik = joker ? this.joker : regel ? this.sonderregeln.get(regel) : this.module.get(serverInfo.kind);
        if (!fabrik) {
            this.feld.innerHTML = `<div class="layout-empty">Dieses Minispiel kennt das Telefon noch nicht.</div>`;
            return null;
        }

        this.modul = fabrik({ timer: this.timer, now: this.now });
        this.modul.mount(this.feld);
        this.modul.setLocked?.(this.locked);
        return this.modul;
    }

    setLocked(locked) {
        this.locked = !!locked;
        this.modul?.setLocked?.(this.locked);
    }

    stoppeCountdown() {
        if (this.countdownUhr != null) this.timer.clearTimeout(this.countdownUhr);
        this.countdownUhr = null;
    }

    dispose() {
        this.stoppeCountdown();
        this.modul?.dispose?.();
        this.modul = null;
    }
}
