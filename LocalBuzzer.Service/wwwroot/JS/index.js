import { Layouts } from "./constants.js";
import { dom, resolveAccessKey, clearPlayerCookie, merkePlatz, gemerkterPlatz, showError, getErrMsg, toast, nextRetryDelay, setConnectionIndicator } from "./helpers.js";
import { JoinFlow } from "./join.js";
import { LayoutManager, EXCLUDED_TEXT } from "./layoutManager.js";
import { BuzzerLayout } from "./layouts/buzzerLayout.js";
import { KeySelectLayout } from "./layouts/keySelectLayout.js";
import { InputLayout } from "./layouts/inputLayout.js";
import { MinigameLayout, vorDerFrage } from "./minispiele/rahmen.js";
import { PublikumsKarte } from "./publikum.js";
import { zeigeTeam } from "./team.js";
import { setzeStil, setzeStimmung, stimmungFuer } from "./bewegung.js";
import { wachHalten } from "./wachbleiben.js";
import { istZuschauer, starteZuschauer } from "./zuschauer.js";

const WAITING_FOR_HOST = "Verbunden – warte auf den Spielleiter";

const state = {
    accessKey: null,
    playerName: "—",
    round: 0,
    resetCount: 0,
    currentLayout: Layouts.None,
    layoutInfo: null,
    currentLayoutLocked: true,
    allLocked: false,
    zeitAbgelaufen: false,
    excluded: false,
    excludedReason: null,
    winner: null,
    teamVote: null,
    replaced: false,
    beendet: false,
    conn: null
};

const layoutManager = new LayoutManager(state);
const publikum = new PublikumsKarte(dom.publikum, () => invokeOrReport("PublikumAnsehen", state.resetCount));
let ersterStand = true;

function buildContext() {
    return {
        host: dom.host,
        playerName: state.playerName,
        round: state.round,
        resetCount: state.resetCount,
        currentLayout: state.currentLayout,
        layoutInfo: state.layoutInfo,
        currentLayoutLocked: state.currentLayoutLocked,
        allLocked: state.allLocked,
        excluded: state.excluded,
        excludedReason: state.excludedReason,
        winner: state.winner,
        teamVote: state.teamVote
    };
}

function buildStatusText() {
    // M33: nach dem Countdown gesperrt, bis der Spielleiter wieder freigibt.
    if (state.zeitAbgelaufen) {
        return `Runde ${state.round}: Zeit ist um – warte auf den Spielleiter`;
    }

    if (state.winner) {
        return `Runde ${state.round}: Gewinner: ${state.winner}`;
    }

    // M35 C3b: Auktion, Experte, Allianz - nur einige antworten.
    if (state.excluded) {
        return `Runde ${state.round}: ${EXCLUDED_TEXT}`;
    }

    switch (state.currentLayout) {
        case Layouts.Buzzer:
            return `Runde ${state.round}: bereit`;
        case Layouts.KeySelect:
            // M62: die Tasten kommen erst mit den Antworten am Beamer - bis dahin gibt es nichts auszuwaehlen.
            return `Runde ${state.round}: ${Object.keys(state.layoutInfo?.keysAndDesignations ?? {}).length > 0 ? "Auswahl treffen" : "Die Antworten kommen gleich"}`;
        case Layouts.Input:
            return `Runde ${state.round}: Eingabe erwartet`;
        case Layouts.Minigame:
            return `Runde ${state.round}: ${vorDerFrage(state.layoutInfo ?? {}) ? "Vor der Frage" : "Minispiel"}`;
        default:
            return state.round > 0
                ? `Runde ${state.round}: warte auf den Spielleiter`
                : WAITING_FOR_HOST;
    }
}

function applyServerState(serverState) {
    const previousLayout = state.currentLayout;
    const warAbgelaufen = state.zeitAbgelaufen;

    state.playerName = serverState.playerName ?? state.playerName;
    state.round = serverState.round ?? state.round;
    state.resetCount = serverState.resetCount ?? state.resetCount;
    state.currentLayout = serverState.layout ?? Layouts.None;
    state.layoutInfo = serverState.layoutInfo ?? null;
    state.currentLayoutLocked = serverState.currentLayoutLocked ?? true;
    state.allLocked = serverState.allLocked ?? false;
    state.zeitAbgelaufen = serverState.zeitAbgelaufen ?? false;
    state.excluded = serverState.excludedFromQuestion ?? false;
    state.excludedReason = serverState.excludedReason ?? null;
    state.winner = serverState.winner ?? null;
    state.teamVote = serverState.team?.vote ?? null;

    if (state.zeitAbgelaufen && !warAbgelaufen) {
        toast("warning", "Zeit ist um – Eingaben gesperrt");
    } else if (!state.zeitAbgelaufen && warAbgelaufen && state.currentLayout !== Layouts.None) {
        toast("info", "Weiter – Eingaben wieder frei");
    }

    dom.name.textContent = state.playerName || "—";
    dom.status.textContent = buildStatusText();
    zeigeTeam(dom.team, serverState.team ?? null);
    publikum.zeige(serverState.audience ?? null);
    setzeStil(serverState.animationScheme);
    setzeStimmung(stimmungFuer({
        winner: state.winner,
        playerName: state.playerName,
        gesperrt: state.currentLayoutLocked || state.allLocked || state.excluded,
        spielt: state.currentLayout !== Layouts.None
    }));

    const context = buildContext();

    // Auch der erste Stand baut auf: ohne Frage bliebe die Seite sonst leer statt "Warten auf die nächste Frage" zu zeigen.
    if (ersterStand || previousLayout !== state.currentLayout) {
        ersterStand = false;
        layoutManager.switchTo(state.currentLayout, context);
    } else {
        layoutManager.update(context);
    }
}

// Meldet einen fehlgeschlagenen Hub-Aufruf und wirft ihn weiter, damit das Layout seine Sperre zuruecknehmen kann.
async function invokeOrReport(method, payload) {
    try {
        if (payload === undefined) {
            await state.conn.invoke(method);
        } else {
            await state.conn.invoke(method, payload);
        }
    } catch (e) {
        const m = getErrMsg(e);
        showError(m);
        toast("error", m);
        throw e;
    }
}

function registerLayouts() {
    layoutManager.register(Layouts.Buzzer, new BuzzerLayout({
        buzz: () => invokeOrReport("Buzz")
    }));

    layoutManager.register(Layouts.KeySelect, new KeySelectLayout({
        submitSelection: (payload) => invokeOrReport("SelectionResults", payload)
    }));

    layoutManager.register(Layouts.Input, new InputLayout({
        submitInput: (payload) => invokeOrReport("SubmitInput", payload)
    }));

    // M35 B3: ein Eingang fuer alle Minispiele, geprueft am Server.
    layoutManager.register(Layouts.Minigame, new MinigameLayout({
        submitAction: (aktion) => invokeOrReport("SpielAktion", aktion)
    }));
}

// Gehoert die gespeicherte Kennung nicht (mehr) zum Spiel, hilft Neuladen nicht - dann mit Namen neu anmelden.
function isUnknownPlayer(reason) {
    return /gehört nicht zum laufenden Spiel|Spieler-Kennung/.test(reason ?? "");
}

// Endzustand ohne Verbindung: Grund zeigen, Toast ohne Ablauf, grosser Knopf zum Neuladen.
function showDisconnected(reason) {
    setConnectionIndicator("disconnected");
    showError(reason);
    dom.status.textContent = "Nicht verbunden";
    toast("error", reason, { timeout: 0 });

    const unknown = isUnknownPlayer(reason);
    if (unknown) clearPlayerCookie();
    layoutManager.showNotice(dom.host, {
        text: reason,
        buttonLabel: unknown ? "Mit Namen anmelden" : "Neu verbinden",
        onButton: unknown ? () => location.replace("/?join=1") : () => location.reload()
    });
}

async function startJoin() {
    // "getrennt" klaenge nach einer Stoerung - vor dem Anmelden gibt es noch nichts zu trennen.
    if (dom.connection) dom.connection.hidden = true;
    dom.name.textContent = "Anmelden";
    showError("");
    await new JoinFlow({
        host: dom.host,
        setStatus: (text) => { dom.status.textContent = text; },
        bisher: gemerkterPlatz()
    }).start();
}

// Eine neuere Verbindung desselben Spielers hat diese abgeloest: bewusst beenden, nicht neu verbinden.
async function handleReplaced(text) {
    state.replaced = true;
    const message = text || "Dieser Spieler ist inzwischen auf einem anderen Gerät angemeldet.";

    setConnectionIndicator("disconnected");
    showError("");
    dom.status.textContent = "Verbindung beendet";
    layoutManager.showNotice(dom.host, {
        text: message,
        buttonLabel: "Hier weiterspielen",
        onButton: () => location.reload()
    });

    await state.conn.stop();
}

// Die Spielleitung hat den Server beendet: das ist keine Stoerung. Die Seite versucht es still weiter und ist beim
// naechsten Start von selbst wieder da - ein Knopf zum Neuladen fuehrte jetzt nur auf eine Fehlerseite (M82).
function zeigeBeendet() {
    state.beendet = true;
    ersterStand = true;
    dom.status.textContent = "Buzzer aus";
    layoutManager.showSentence(dom.host, "Der Spielleiter hat den Buzzer beendet. Geht es weiter, bist du von selbst wieder dabei.");
}

function registerConnectionEvents(conn) {
    conn.on("ServerEnds", zeigeBeendet);

    conn.on("Assigned", (serverState) => {
        state.beendet = false;
        showError("");
        applyServerState(serverState);
        merkePlatz(state.playerName);
        toast("info", `${state.playerName} verbunden`);
    });

    conn.on("StateChanged", (serverState) => {
        showError("");
        applyServerState(serverState);

        if (state.allLocked || state.currentLayoutLocked) {
            layoutManager.lockCurrent();
        }

        if (state.winner) {
            toast("warning", `Runde ${state.round}: Gewinner: ${state.winner}`);
        }
    });

    conn.on("Replaced", handleReplaced);

    conn.onreconnecting(() => {
        if (state.beendet) {
            setConnectionIndicator("disconnected");
            return;
        }

        const m = "Verbindung verloren – verbinde neu …";
        setConnectionIndicator("reconnecting");
        dom.status.textContent = m;
        layoutManager.lockCurrent();
        toast("warning", m);
    });

    conn.onreconnected(() => {
        setConnectionIndicator("connected");
        // Nicht "Wieder verbunden" in die Kopfzeile: es bliebe dort stehen, wo der Stand der Runde hingehoert.
        dom.status.textContent = buildStatusText();
        toast("info", "Wieder verbunden");
    });

    conn.onclose((closeErr) => {
        if (state.replaced) return;
        showDisconnected(closeErr ? getErrMsg(closeErr) : "Verbindung geschlossen.");
    });
}

async function start() {
    dom.status.textContent = "Verbinde…";

    // E07: ohne Spielerplatz - eigene Verbindung, eigene Ansicht.
    if (istZuschauer(location.search)) {
        await starteZuschauer();
        return;
    }

    // Der QR-Code fuer alle fragt immer nach dem Namen. Wer schon verbunden war, sieht zuerst "Weiter als …".
    const neuAnmelden = new URLSearchParams(location.search).get("join") === "1";

    state.accessKey = neuAnmelden ? null : resolveAccessKey();
    if (!state.accessKey) {
        await startJoin();
        return;
    }

    registerLayouts();

    const conn = new signalR.HubConnectionBuilder()
        .withUrl(`/hub?key=${encodeURIComponent(state.accessKey)}`)
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: nextRetryDelay })
        .build();

    state.conn = conn;
    registerConnectionEvents(conn);

    try {
        await conn.start();
        showError("");
        setConnectionIndicator("connected");
        // Der erste Stand kann vor dieser Zeile da sein - dann laeuft vielleicht schon eine Runde.
        dom.status.textContent = buildStatusText();
    } catch (e) {
        showDisconnected(getErrMsg(e));
    }
}

// Ab dem ersten Tipp bleibt der Bildschirm an - auch schon waehrend des Anmeldens.
wachHalten();

start();
