// Minispiel Farbfolge (M53) am Telefon: erst zeigen, dann nachtippen; waehrend des Zeigens zaehlt kein Tipp.
import { baueDom } from "./dom-ersatz.mjs";
import { baueUhr } from "./uhr-ersatz.mjs";

const { wurzel } = baueDom();
const uhr = baueUhr();

const { FarbfolgeModul, endeText } = await import("../../../LocalBuzzer.Service/wwwroot/JS/minispiele/farbfolge.js");

let fehler = 0;
let gesendet = [];
const senden = async (payload) => { gesendet.push(payload); };

function pruefe(bedingung, satz) {
    if (bedingung) return;
    console.error("ROT: " + satz);
    fehler++;
}

const el = (klasse) => wurzel.querySelector(klasse);
const alle = (klasse) => wurzel.querySelectorAll(klasse);
const text = (klasse) => el(klasse).textContent;


function neu() {
    wurzel.children = [];
    gesendet = [];
    const modul = new FarbfolgeModul({ timer: uhr.timer, now: uhr.now });
    modul.mount(wurzel);
    modul.setLocked(false);
    return modul;
}

const stand = (mehr = {}) => ({
    durationSeconds: 120, remainingMs: 120000, length: 3, sequence: [0, 2, 2], stepMs: 650, ownLength: 0,
    isWinner: false, winnerNames: [], winnerLength: 0, ...mehr
});
const felder = () => alle("farbfolge-feld");
const leuchtend = () => felder().map((f, i) => f.classList.contains("farbfolge-an") ? i : -1).filter(i => i >= 0).join();

let modul = neu();
modul.starte(stand({ length: 0, sequence: [] }), senden);
felder()[0].click();
pruefe(gesendet.length === 0 && leuchtend() === "", "Vor der ersten Folge nimmt das Brett Tipps an.");

// --- Die Folge kommt nach: 0, 2, 2 - zwei gleiche Farben sind durch eine Pause getrennt ---
modul.aktualisiere(stand());
const verlauf = [];
for (let t = 0; t < 2700; t += 50) {
    uhr.vor(50);
    if (verlauf.at(-1) !== leuchtend()) verlauf.push(leuchtend());
}
pruefe(verlauf.join("|") === "|0||2||2|", "Gezeigt wurde etwas anderes: " + verlauf.join("|"));

// --- Waehrend des Zeigens zaehlt kein Tipp ---
modul.dispose();
modul = neu();
modul.starte(stand(), senden);
uhr.vor(700);
felder()[1].click();
uhr.vor(3000);
pruefe(text("party-hinweis") === "Tippe die Folge nach: 0 von 3", "Ein Tipp waehrend des Zeigens zaehlte: " + text("party-hinweis"));

// --- Nachtippen: erst die ganze Folge geht hinaus, genau einmal ---
for (const i of [0, 2]) felder()[i].click();
pruefe(gesendet.length === 0, "Eine halbe Folge wurde gesendet.");
felder()[2].click();
felder()[3].click();
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ length: 3, colors: [0, 2, 2] }]), "Nicht genau die Folge: " + JSON.stringify(gesendet));

// --- Der Server schickt die laengere Folge ---
modul.aktualisiere(stand({ length: 4, sequence: [0, 2, 2, 1], ownLength: 3 }));
pruefe(text("party-hinweis") === "Merk dir 4 Farben!", "Die naechste Folge beginnt nicht: " + text("party-hinweis"));
pruefe(text("party-stand").startsWith("Geschafft: 3"), "Der eigene Stand fehlt: " + text("party-stand"));

// --- Ein Stand mit derselben Laenge mitten im Tippen wirft die Eingabe nicht weg ---
uhr.vor(4000);
felder()[0].click();
modul.aktualisiere(stand({ length: 4, sequence: [0, 2, 2, 1], ownLength: 3 }));
pruefe(text("party-hinweis") === "Tippe die Folge nach: 1 von 4", "Ein Stand mitten im Tippen setzt zurueck: " + text("party-hinweis"));

// --- Bleibt die Antwort aus, kommt dieselbe Folge noch einmal ---
for (const i of [2, 2, 1]) felder()[i].click();
uhr.vor(3000);
pruefe(text("party-hinweis") === "Merk dir 4 Farben!", "Ohne Antwort bleibt das Telefon stehen: " + text("party-hinweis"));

modul.zeigeErgebnis(stand({ ownLength: 3 }));
pruefe(text("party-hinweis") === "Vorbei! Deine längste Folge: 3 Farben.", "Das Ergebnis fehlt: " + text("party-hinweis"));
pruefe(el("farbfolge-brett").hidden === true, "Nach dem Fehler steht das Brett noch da.");
pruefe(endeText({ ownLength: 3, winnerNames: ["Anna"], winnerLength: 7 }) === "Deine längste Folge: 3 Farben. Die längste schaffte Anna: 7 Farben.", "Das Ende fehlt.");
pruefe(endeText({ ownLength: 7, isWinner: true, winnerNames: ["Anna"] }).startsWith("🏆 Gewonnen!"), "Der Sieg fehlt.");
modul.dispose();
pruefe(uhr.offen() === 0, "Nach dem Aufraeumen laeuft noch eine Uhr.");
pruefe(new Set(felder().map(f => f.textContent)).size === 4, "Zwei Felder tragen dasselbe Zeichen - dann bliebe nur die Farbe.");

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("farbfolge: alle Zusicherungen gruen.");
