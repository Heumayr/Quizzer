// Wiederkommen (M82): wer den QR-Code fuer alle noch einmal scannt, spielt mit einem Tipp an seinem Platz weiter.
// Frueher vergass die Seite den Platz beim Scannen, und die Spielleitung musste jeden ein zweites Mal annehmen.

import { baueDom } from "./dom-ersatz.mjs";

const { dokument } = baueDom();
dokument.addEventListener = () => { };
dokument.removeEventListener = () => { };
dokument.body = dokument.createElement("body");

const speicher = new Map();
const lager = { getItem: k => speicher.get(k) ?? null, setItem: (k, v) => speicher.set(k, String(v)), removeItem: k => speicher.delete(k) };
globalThis.window ??= {};
window.localStorage = lager;
window.sessionStorage = { getItem: () => null, setItem() { }, removeItem() { } };

const ziele = [];
globalThis.location = { search: "?join=1", replace: u => ziele.push(u), reload() { } };
globalThis.fetch = async () => ({ ok: true, status: 200, json: async () => [{ candidateId: "k-1", name: "Anna" }] });

let verbindungen = 0;
globalThis.signalR = { HubConnectionBuilder: class { constructor() { verbindungen++; } } };

const { COOKIE_NAME } = await import("../../../LocalBuzzer.Service/wwwroot/JS/constants.js");
const { merkePlatz, gemerkterPlatz } = await import("../../../LocalBuzzer.Service/wwwroot/JS/helpers.js");

let fehler = 0;

function pruefe(bedingung, satz) {
    if (bedingung) return;
    console.error("ROT: " + satz);
    fehler++;
}

// --- Der Name allein reicht nicht: ohne Schluessel gibt es keinen Platz, an den man zurueckkoennte ---
merkePlatz("Bert");
pruefe(gemerkterPlatz() === null, "Ohne Schluessel ist ein Platz gemerkt.");
dokument.cookie = `${COOKIE_NAME}=pruefschluessel-0123456789`;
pruefe(gemerkterPlatz() === "Bert", "Gemerkt ist: " + gemerkterPlatz());

// --- Der QR-Code fuer alle: erst fragen, nicht von selbst verbinden ---
await import("../../../LocalBuzzer.Service/wwwroot/JS/index.js");
await new Promise(r => setTimeout(r, 10));

const knopf = dokument.getElementById("layout_host").querySelector(".join-weiter");
pruefe(verbindungen === 0, "Die Seite verbindet sich, bevor jemand gewaehlt hat.");
pruefe(knopf?.textContent === "Weiter als Bert", "Der Knopf heisst: " + knopf?.textContent);
pruefe(dokument.getElementById("connection").hidden === true, "Vor dem Anmelden steht \"getrennt\" da.");
knopf?.click();
pruefe(ziele.join() === "/", "Der Knopf fuehrt nach: " + ziele.join());

// --- Ein gesperrter Speicher (privater Modus) haelt niemanden auf ---
window.localStorage = { getItem() { throw new Error("gesperrt"); }, setItem() { throw new Error("gesperrt"); } };
merkePlatz("Bert");
pruefe(gemerkterPlatz() === null, "Trotz gesperrtem Speicher ist ein Platz gemerkt.");
window.localStorage = lager;

// --- Gehoert der Schluessel nicht mehr zum Spiel, wird er vergessen: sonst fuehrte "Weiter als Bert" im Kreis ---
location.search = "";
globalThis.signalR = {
    HubConnectionBuilder: class {
        withUrl() { return this; }
        withAutomaticReconnect() { return this; }
        build() {
            return {
                on() { }, onreconnecting() { }, onreconnected() { }, onclose() { },
                start: async () => { throw new Error("HubException: Dieser Spieler gehört nicht zum laufenden Spiel."); }
            };
        }
    }
};
pruefe(gemerkterPlatz() === "Bert", "Vor dem Verbinden ist kein Platz gemerkt - die Pruefung misst nichts.");
await import("../../../LocalBuzzer.Service/wwwroot/JS/index.js?zweiter-aufruf");
await new Promise(r => setTimeout(r, 10));
pruefe(gemerkterPlatz() === null, "Der fremde Platz bleibt gemerkt.");

// --- Wiederkommen mitten in der Runde: der erste Stand ist da, bevor das Verbinden zu Ende ist - oben steht die Runde ---
const gemeldet = {};
location.search = "?key=pruefschluessel-0123456789";
globalThis.signalR = {
    HubConnectionBuilder: class {
        withUrl() { return this; }
        withAutomaticReconnect() { return this; }
        build() {
            return {
                on(name, fn) { gemeldet[name] = fn; }, onreconnecting() { }, onreconnected() { }, onclose() { },
                start: async () => gemeldet.Assigned({ playerName: "Clara", round: 3, resetCount: 5, layout: 1, currentLayoutLocked: false })
            };
        }
    }
};
await import("../../../LocalBuzzer.Service/wwwroot/JS/index.js?dritter-aufruf");
await new Promise(r => setTimeout(r, 10));
pruefe(dokument.getElementById("status").textContent === "Runde 3: bereit", "Oben steht: " + dokument.getElementById("status").textContent);
pruefe(gemerkterPlatz() === "Clara", "Gemerkt ist nach dem Verbinden: " + gemerkterPlatz());

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("wiederkommen: alle Zusicherungen gruen.");
