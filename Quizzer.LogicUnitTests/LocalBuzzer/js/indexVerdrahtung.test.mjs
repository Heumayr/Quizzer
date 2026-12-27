// Die Verdrahtung in index.js (M37 P8, P6-8): der Stand des Servers geht als Kontext an das Layout - die Team-Abstimmung
// (team.vote) als teamVote. Die anderen Node-Tests bauen den Kontext selbst und saehen eine fehlende Zeile hier nicht.
//
// index.js laedt mit Seiteneffekten (start(): Verbindung aufbauen) - ersetzt werden deshalb nur, was es von aussen braucht:
// SignalR, die Adresse mit Kennung und was wachbleiben.js am Dokument anfasst. Der Hub ist ein Ersatz, der die Ereignisse
// "Assigned" und "StateChanged" von Hand ausloest.

import { baueDom } from "./dom-ersatz.mjs";

const { dokument } = baueDom();
dokument.addEventListener = () => {};
dokument.removeEventListener = () => {};
dokument.body = dokument.createElement("body");
globalThis.location = { search: "?key=pruefschluessel-0123456789" };

const ereignis = {};
const gerufen = [];

globalThis.signalR = {
    HubConnectionBuilder: class {
        withUrl() { return this; }
        withAutomaticReconnect() { return this; }
        build() {
            return {
                on: (name, fn) => { ereignis[name] = fn; },
                onreconnecting: fn => { ereignis.reconnecting = fn; }, onreconnected: fn => { ereignis.reconnected = fn; }, onclose() {},
                start: async () => {},
                invoke: async (...a) => { gerufen.push(a); }
            };
        }
    }
};

const { Layouts } = await import("../../../LocalBuzzer.Service/wwwroot/JS/constants.js");
await import("../../../LocalBuzzer.Service/wwwroot/JS/index.js");
await new Promise(r => setTimeout(r, 0));

let fehler = 0;

function pruefe(bedingung, satz) {
    if (bedingung) return;

    console.error("ROT: " + satz);
    fehler++;
}

const stand = (resetCount, vote) => ({
    playerName: "Anna",
    round: 1,
    resetCount,
    layout: Layouts.KeySelect,
    layoutInfo: {
        questionId: "77777777-7777-7777-7777-777777777777",
        keysAndDesignations: { A: "Rom", B: "Paris" },
        showDesignations: true,
        maxAllowedSelections: 1
    },
    currentLayoutLocked: false,
    allLocked: false,
    team: { name: "Rot", symbol: "▲", colorIndex: 0, speaker: "", vote }
});

const laeuft = own => ({ own, voted: own.length, of: 2, closed: false, result: "" });

const publikum = dokument.getElementById("publikum");
const host = dokument.getElementById("layout_host");
const knopf = () => host.querySelector(".commit-btn");
const gewaehlt = () => host.querySelectorAll(".key-btn").filter(b => b.classList.contains("selected")).map(b => b.dataset.key).join("");

pruefe(typeof ereignis.Assigned === "function" && typeof ereignis.StateChanged === "function",
    "index.js meldet sich nicht fuer Assigned und StateChanged an - der Ersatz misst nichts.");

// --- Verbunden, noch keine Frage: der Satz steht da, die Seite bleibt nicht leer ---
ereignis.Assigned({ playerName: "Anna", round: 0, resetCount: 0, layout: Layouts.None });
pruefe(dokument.getElementById("layout_host").querySelector(".layout-empty") !== null,
    "Vor der ersten Frage ist die Seite leer.");

// --- Wiederkommen mitten in der Abstimmung: der erste Stand baut das Layout mit der gezaehlten Stimme ---
ereignis.Assigned(stand(1, laeuft(["A"])));

pruefe(knopf()?.textContent === "Abgegeben ✓" && gewaehlt() === "A",
    "Beim Aufbau kommt die gezaehlte Stimme nicht im Layout an: " + gewaehlt() + " / " + knopf()?.textContent);

// --- Neue Runde ohne Stimme, dann zaehlt der Server eine: der folgende Stand erreicht das Layout ueber update ---
ereignis.StateChanged(stand(2, laeuft([])));
pruefe(knopf()?.textContent === "Auswahl bestätigen", "Die neue Runde ohne Stimme zeigt: " + knopf()?.textContent);

ereignis.StateChanged(stand(2, laeuft(["B"])));

pruefe(knopf()?.textContent === "Abgegeben ✓" && gewaehlt() === "B",
    "Ein Stand mit gezaehlter Stimme kommt nicht im Layout an: " + gewaehlt() + " / " + knopf()?.textContent);

// --- Der Publikumsjoker (E07): der Stand kommt an der Karte an, der Knopf ruft den Hub mit der Marke der Runde ---
pruefe(publikum.hidden === true, "Ohne Publikumsjoker ist die Karte zu sehen.");
ereignis.StateChanged({ ...stand(3, laeuft([])), audience: { voted: 2, of: 3, canLook: true, looked: false, rows: [] } });
pruefe(publikum.hidden === false, "Der Publikumsjoker kommt nicht an der Karte an.");
publikum.querySelector(".publikum-knopf")?.click();
await new Promise(r => setTimeout(r, 0));
pruefe(JSON.stringify(gerufen) === JSON.stringify([["PublikumAnsehen", 3]]), "Der Knopf ruft: " + JSON.stringify(gerufen));

// --- Wieder verbunden mitten in der Runde: in der Kopfzeile steht der Stand der Runde, nicht die Verbindung ---
const kopf = dokument.getElementById("status");
ereignis.reconnecting();
pruefe(kopf.textContent.startsWith("Verbindung verloren"), "Beim Abriss steht oben: " + kopf.textContent);
ereignis.reconnected();
pruefe(kopf.textContent === "Runde 1: Auswahl treffen", "Nach dem Wiederverbinden steht oben: " + kopf.textContent);

// --- Bevor der Beamer die erste Antwort zeigt, gibt es nichts auszuwaehlen (M82) ---
const nochOhne = stand(3, laeuft([]));
nochOhne.layoutInfo.keysAndDesignations = {};
ereignis.StateChanged(nochOhne);
pruefe(kopf.textContent === "Runde 1: Die Antworten kommen gleich", "Ohne Antworten steht oben: " + kopf.textContent);
ereignis.StateChanged(stand(3, laeuft([])));
pruefe(kopf.textContent === "Runde 1: Auswahl treffen", "Mit Antworten steht oben: " + kopf.textContent);

// --- Die Spielleitung beendet den Server (M82): ein Satz statt einer Stoerung, und beim naechsten Start ist alles wieder da ---
const verbindung = dokument.getElementById("connection");
ereignis.ServerEnds();
ereignis.reconnecting();
pruefe(host.querySelector(".layout-empty")?.textContent.includes("von selbst wieder dabei"), "Nach dem Beenden steht da: " + host.textContent);
pruefe(kopf.textContent === "Buzzer aus" && verbindung.dataset.state === "disconnected",
    "Das Beenden sieht aus wie eine Stoerung: " + kopf.textContent + " / " + verbindung.dataset.state);

ereignis.Assigned(stand(4, laeuft(["B"])));
ereignis.reconnected();
pruefe(gewaehlt() === "B" && kopf.textContent === "Runde 1: Auswahl treffen", "Nach dem naechsten Start fehlt die Frage: " + kopf.textContent);
ereignis.reconnecting();
pruefe(kopf.textContent.startsWith("Verbindung verloren"), "Ein echter Abriss danach gilt noch als Beenden.");

// --- Vorphase einer Sonderregel (M82): sie laeuft im Minispiel-Rahmen, ist aber keins ---
const vorphase = (resetCount, layoutInfo) => ({ playerName: "Anna", round: 2, resetCount, layout: Layouts.Minigame, layoutInfo });
ereignis.StateChanged(vorphase(5, { title: "Experte", specialRule: 5 }));
pruefe(kopf.textContent === "Runde 2: Vor der Frage", "In der Vorphase steht oben: " + kopf.textContent);
ereignis.StateChanged(vorphase(6, { title: "Memory", kind: 11 }));
pruefe(kopf.textContent === "Runde 2: Minispiel", "Im Minispiel steht oben: " + kopf.textContent);

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("indexVerdrahtung: alle Zusicherungen gruen.");
