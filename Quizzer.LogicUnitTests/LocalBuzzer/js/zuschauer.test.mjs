// Die Ansicht der Zuschauer (E07): warten, abstimmen, umstimmen, Ergebnis nach dem Schluss - und die Verbindung dazu.

import { baueDom } from "./dom-ersatz.mjs";

const { dokument } = baueDom();
const meldungen = [];
window.show_toast = (art, text) => meldungen.push(`${art}: ${text}`);

const ereignis = {};
const gerufen = [];
let adresse = null;
let gestoppt = 0;
let antwort = async () => {};

globalThis.signalR = {
    HubConnectionBuilder: class {
        withUrl(url) { adresse = url; return this; }
        withAutomaticReconnect() { return this; }
        build() {
            return {
                on: (name, fn) => { ereignis[name] = fn; },
                onreconnecting: fn => { ereignis.reconnecting = fn; },
                onreconnected: fn => { ereignis.reconnected = fn; },
                onclose: fn => { ereignis.close = fn; },
                start: async () => {},
                stop: async () => { gestoppt++; },
                invoke: async (methode, nutzlast) => { gerufen.push({ methode, nutzlast }); await antwort(nutzlast); }
            };
        }
    }
};

const speicher = new Map();
window.localStorage = { getItem: k => speicher.get(k) ?? null, setItem: (k, v) => speicher.set(k, v) };
const ziele = [];
globalThis.location = { search: "?zuschauer=1", replace: url => ziele.push(url), reload() {} };

const { istZuschauer, kennung, neueKennung, starteZuschauer, Texte, ZUSCHAUER_KEY } = await import("../../../LocalBuzzer.Service/wwwroot/JS/zuschauer.js");
const { isGuid } = await import("../../../LocalBuzzer.Service/wwwroot/JS/helpers.js");

let fehler = 0;

function pruefe(bedingung, satz) {
    if (bedingung) return;
    console.error("ROT: " + satz);
    fehler++;
}

const host = dokument.getElementById("layout_host");
const tasten = () => host.querySelectorAll(".zuschauer-taste");
const texte = () => host.querySelectorAll(".zuschauer-text").map(t => t.textContent).join(" / ");
const gleich = () => new Promise(r => setTimeout(r, 0));
const stand = mehr => ({ resetCount: 4, options: { B: "Paris", A: "Rom" }, showDesignations: true, open: true, ownKey: null, results: [], animationScheme: 0, ...mehr });

// --- Wer Zuschauer ist, sagt die Adresse; die Kennung ist eine GUID, auch ohne https, und bleibt ---
pruefe(istZuschauer("?zuschauer=1") && !istZuschauer("?key=abc") && !istZuschauer("?zuschauer=0"), "Die Adresse wird falsch gelesen.");
pruefe(isGuid(neueKennung()) && neueKennung() !== neueKennung(), "Die Kennung ist keine frische GUID.");
pruefe(isGuid(kennung({ getItem() { throw new Error("gesperrt"); } })), "Ohne Speicher gibt es keine Kennung.");

await starteZuschauer();
pruefe(adresse === `/zuschauer?kennung=${speicher.get(ZUSCHAUER_KEY)}`, "Verbunden wird mit: " + adresse);
pruefe(adresse.endsWith(kennung(window.localStorage)), "Die Kennung wechselt beim Neuladen.");

// --- Nichts abzustimmen: der Satz und der Weg zurueck zum Mitspielen ---
ereignis.SpectatorState(stand({ options: {}, open: false }));
pruefe(texte() === Texte.warten && tasten().length === 0, "Ohne Frage steht da: " + texte());
host.querySelector(".zuschauer-mitspielen").click();
pruefe(ziele.join() === "/?join=1", "„Doch mitspielen\" fuehrt nach: " + ziele.join());

// --- Abstimmen: Tasten in Reihenfolge, eine Anfrage mit Rundenmarke, gezeigt wird die gezaehlte Stimme ---
ereignis.SpectatorState(stand());
pruefe(tasten().map(t => t.textContent).join(" | ") === "A: Rom | B: Paris", "Die Tasten: " + tasten().map(t => t.textContent).join(" | "));

antwort = async n => ereignis.SpectatorState(stand({ ownKey: n.key }));
const [ersteTaste, zweiteTaste] = tasten();
ersteTaste.click();
zweiteTaste.click();
await gleich();
pruefe(gerufen.length === 1 && gerufen[0].methode === "Vote", "Zwei schnelle Tipps ergeben " + gerufen.length + " Stimmen.");
pruefe(gerufen[0]?.nutzlast.key === "A" && gerufen[0]?.nutzlast.resetCount === 4, "Geschickt: " + JSON.stringify(gerufen[0]?.nutzlast));
pruefe(tasten()[0].classList.contains("zuschauer-gewaehlt") && tasten()[0].getAttribute("aria-pressed") === "true", "Die eigene Stimme ist nicht markiert.");
pruefe(texte().startsWith("Deine Stimme: A"), "Die eigene Stimme steht nicht als Text da: " + texte());
pruefe(tasten()[1].disabled === false, "Umstimmen ist gesperrt.");
tasten()[0].click();
await gleich();
pruefe(gerufen.length === 1, "Dieselbe Stimme geht noch einmal hinaus.");

// --- Verworfen: gesagt, und markiert bleibt die gezaehlte ---
antwort = async () => ereignis.SpectatorState(stand({ ownKey: "A" }));
tasten()[1].click();
await gleich();
pruefe(meldungen.some(m => m.includes(Texte.verworfen)), "Eine verworfene Stimme wird nicht gemeldet.");
pruefe(tasten()[0].classList.contains("zuschauer-gewaehlt") && !tasten()[1].classList.contains("zuschauer-gewaehlt"), "Markiert ist die verworfene Stimme.");

// --- Beschriftung nur am Beamer ---
ereignis.SpectatorState(stand({ showDesignations: false, options: { A: "", B: "" } }));
pruefe(tasten().map(t => t.textContent).join("") === "AB", "Ohne Beschriftung steht da: " + tasten().map(t => t.textContent).join(" | "));

// --- Zu: Ergebnis als Text, keine Tasten; ohne Stimmen der Satz ---
ereignis.SpectatorState(stand({ open: false, ownKey: "A", results: [{ key: "A", votes: 3, percent: 75 }, { key: "B", votes: 1, percent: 25 }] }));
pruefe(tasten().length === 0 && host.querySelectorAll(".publikum-anteil").map(z => z.textContent).join(" | ") === "A: 75 % (3) | B: 25 % (1)", "Das Ergebnis fehlt.");
ereignis.SpectatorState(stand({ open: false }));
pruefe(texte() === Texte.zuOhneStimmen, "Zu ohne Stimmen steht da: " + texte());

// --- Verbindung weg: Tasten zu, danach wieder offen; abgeloest: gestoppt und gesagt ---
ereignis.SpectatorState(stand());
ereignis.reconnecting();
pruefe(tasten().every(t => t.disabled), "Ohne Verbindung sind die Tasten offen.");
ereignis.reconnected();
pruefe(tasten().every(t => !t.disabled), "Nach dem Wiederverbinden bleiben die Tasten zu.");

// --- Die Spielleitung beendet den Server (M82): das ist keine verlorene Verbindung ---
const kopf = dokument.getElementById("status");
ereignis.ServerEnds();
ereignis.reconnecting();
pruefe(kopf.textContent.startsWith("Buzzer aus"), "Nach dem Beenden steht oben: " + kopf.textContent);
ereignis.reconnected();
ereignis.reconnecting();
pruefe(kopf.textContent.startsWith("Verbindung verloren"), "Ein echter Abriss danach gilt noch als Beenden.");
ereignis.reconnected();

await ereignis.Replaced("anderes Fenster");
ereignis.close();
pruefe(gestoppt === 1 && host.querySelector(".notice-text")?.textContent === "anderes Fenster", "Die Abloesung steht nicht da.");

// --- index.js: ?zuschauer=1 fuehrt hierher, nicht auf die Beitrittsseite ---
adresse = "";
dokument.addEventListener = dokument.removeEventListener = () => {};
await import("../../../LocalBuzzer.Service/wwwroot/JS/index.js");
await new Promise(r => setTimeout(r, 0));
pruefe(adresse.startsWith("/zuschauer?kennung="), "Die Seite verbindet mit ?zuschauer=1 zu: " + adresse);

if (fehler > 0) {
    console.error(`${fehler} Pruefung(en) rot.`);
    process.exit(1);
}

console.log("zuschauer.test.mjs: alles gruen");
