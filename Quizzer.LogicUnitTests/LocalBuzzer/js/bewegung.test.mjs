// Die Effekte der Telefonseite (JS/bewegung.js): Zier, die nie im Weg steht.
//
// Gemessen wird, was den Abend stoeren koennte: ein Effekt, der liegen bleibt, einer trotz "Bewegung reduzieren",
// ein Browser ohne Web Animations - und Konfetti bei jedem, der nach dem Sieg nur neu verbindet.

import { baueDom } from "./dom-ersatz.mjs";

const { dokument, wurzel } = baueDom();
if (!globalThis.navigator.vibrate) {
    Object.defineProperty(globalThis.navigator, "vibrate", { value: () => {} });
}

let fehler = 0;

function pruefe(bedingung, satz) {
    if (bedingung) return;
    console.error("ROT: " + satz);
    fehler++;
}

const { welle, konfetti, grosseZahl, stimmungFuer, setzeStil } = await import("../../../LocalBuzzer.Service/wwwroot/JS/bewegung.js");
const { BuzzerLayout } = await import("../../../LocalBuzzer.Service/wwwroot/JS/layouts/buzzerLayout.js");

// --- Ohne body und ohne Web Animations: nichts, auch kein Fehler ---
welle();
konfetti();
grosseZahl("3");

// --- Ein Ersatz fuer element.animate, der die Laeufe sammelt ---
dokument.body = dokument.createElement("body");
globalThis.innerWidth = 400;
globalThis.innerHeight = 800;
const Klasse = dokument.body.constructor;
globalThis.Element = Klasse;

let laeufe = [];
Klasse.prototype.animate = function () { const lauf = { el: this }; laeufe.push(lauf); return lauf; };
Klasse.prototype.remove = function () { this.entfernt = true; };

let reduziert = true;
globalThis.matchMedia = () => ({ matches: reduziert });

welle();
konfetti();
grosseZahl("3");
pruefe(laeufe.length === 0, "Trotz 'Bewegung reduzieren' laufen Effekte: " + laeufe.length);

reduziert = false;
grosseZahl("3");
pruefe(laeufe.length === 1 && laeufe[0].el.textContent === "3", "Die grosse Zahl erscheint nicht.");
laeufe[0].onfinish();
pruefe(laeufe[0].el.entfernt === true, "Ein fertiger Effekt bleibt in der Seite liegen.");

// --- Dauertippen: gedeckelt, und danach geht es wieder ---
laeufe = [];
for (let i = 0; i < 50; i++) welle({ clientX: 1, clientY: 1 });
const gedeckelt = laeufe.length;
pruefe(gedeckelt > 0 && gedeckelt <= 8, "Beim Dauertippen laufen zu viele oder keine Wellen: " + gedeckelt);
laeufe.forEach(l => l.onfinish());
welle({ clientX: 1, clientY: 1 });
pruefe(laeufe.length === gedeckelt + 1, "Nach dem Dauertippen kommt keine Welle mehr.");

// --- Konfetti: beim Wechsel zum eigenen Sieg, genau einmal ---
const anna = winner => ({ playerName: "Anna", winner });
const neu = () => { laeufe = []; };
const layout = new BuzzerLayout({ buzz: async () => {} });

neu();
layout.render(wurzel, anna(null));
layout.update(anna("Bert"));
pruefe(laeufe.length === 0, "Konfetti, obwohl ein anderer schneller war.");

layout.render(wurzel, anna(null));
layout.update(anna("Anna"));
const stueck = laeufe.length;
pruefe(stueck > 10, "Der eigene Sieg bekommt kein Konfetti.");
layout.update(anna("Anna"));
pruefe(laeufe.length === stueck, "Derselbe Sieg feiert bei jedem Stand von vorn.");

neu();
layout.render(wurzel, anna("Anna"));
pruefe(laeufe.length === 0, "Wer mit feststehendem Sieg neu aufbaut, bekommt wieder Konfetti.");

// --- Die Stimmung ---
const stimmung = teil => stimmungFuer({ winner: null, playerName: "Anna", gesperrt: false, spielt: true, ...teil });
pruefe(stimmung({}) === "bereit", "Offene Runde ist nicht 'bereit'.");
pruefe(stimmung({ gesperrt: true }) === "ruhe", "Gesperrt ist nicht 'ruhe'.");
pruefe(stimmung({ spielt: false }) === "ruhe", "Ohne Frage ist nicht 'ruhe'.");
pruefe(stimmung({ winner: "Anna", gesperrt: true }) === "dran", "Der Sieger ist nicht 'dran'.");
pruefe(stimmung({ winner: "Bert" }) === "vorbei", "Ein fremder Sieg ist nicht 'vorbei'.");

// --- Die Animationsstile der Designs: jeder kommt an, jeder feiert und zaehlt, jeder hat seine CSS ---
const { AnimationSchemes } = await import("../../../LocalBuzzer.Service/wwwroot/JS/constants.js");
const { readFileSync } = await import("node:fs");
const css = readFileSync(new URL("../../../LocalBuzzer.Service/wwwroot/styles/animationsstile.css", import.meta.url), "utf8");
dokument.documentElement ??= dokument.createElement("html");
const gesetzt = () => dokument.documentElement.dataset.stil;

const gesehen = new Set();
for (const [schluessel, zahl] of Object.entries(AnimationSchemes)) {
    setzeStil(zahl);
    gesehen.add(gesetzt());
    pruefe(zahl === AnimationSchemes.Party || css.includes(`html[data-stil="${gesetzt()}"] .layout-buzzer .buzz-btn`),
        `${schluessel}: kein Aussehen fuer den Buzzer in animationsstile.css.`);

    neu();
    konfetti();
    pruefe(laeufe.length > 10, `${schluessel}: der Sieger wird nicht gefeiert.`);
    neu();
    grosseZahl("3");
    pruefe(laeufe.length === 1, `${schluessel}: die grosse Zahl erscheint nicht.`);
}
pruefe(gesehen.size === Object.keys(AnimationSchemes).length, "Zwei Animationsstile sehen gleich aus: " + [...gesehen].join(", "));

for (const unbekannt of [99, undefined, null]) {
    setzeStil(AnimationSchemes.Neon);
    setzeStil(unbekannt);
    pruefe(gesetzt() === "fantasy", `Ein unbekannter Stil (${unbekannt}) bekommt nicht den Auslieferungsstand, sondern: ${gesetzt()}`);
}

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("bewegung: alle Zusicherungen gruen.");
