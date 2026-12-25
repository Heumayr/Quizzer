// Minispiel Hoeher oder tiefer (M53) am Telefon (Modul vergleich.js): offener Wert, eine Wahl, der naechste Wert erst nach der Runde.
import { baueDom } from "./dom-ersatz.mjs";
import { baueUhr } from "./uhr-ersatz.mjs";

const { wurzel } = baueDom();
const uhr = baueUhr();

const { VergleichModul, endeText } = await import("../../../LocalBuzzer.Service/wwwroot/JS/minispiele/vergleich.js");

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
    const modul = new VergleichModul({ timer: uhr.timer, now: uhr.now });
    modul.mount(wurzel);
    modul.setLocked(false);
    return modul;
}

const stand = (mehr = {}) => ({
    durationSeconds: 20, remainingMs: 20000, currentName: "Eiffelturm", currentValue: "330 m", nextName: "Big Ben", nextValue: null,
    ownHigher: null, ownCorrect: null, stillIn: true, isWinner: false, winnerNames: [], ...mehr
});

let modul = neu();
modul.starte(stand({ currentName: null, currentValue: null, nextName: null }), senden);
pruefe(text("vergleich-offen") === "…", "Vor dem Wert steht etwas anderes da: " + text("vergleich-offen"));
modul.aktualisiere(stand());
pruefe(text("vergleich-offen") === "Eiffelturm: 330 m", "Der offene Wert fehlt: " + text("vergleich-offen"));
pruefe(text("vergleich-frage") === "Ist Big Ben höher oder tiefer?", "Die Frage fehlt: " + text("vergleich-frage"));
const [hoch, runter] = alle("vergleich-taste");
pruefe(hoch.textContent === "▲ Höher" && runter.textContent === "▼ Tiefer", "Die Tasten sagen nicht, was sie tun.");
runter.click();
hoch.click();
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ higher: false }]), "Nicht genau eine Wahl: " + JSON.stringify(gesendet));

modul.zeigeErgebnis(stand({ ownHigher: false }));
pruefe(text("party-hinweis") === "Gewählt: ▼ Tiefer", "Die eigene Wahl fehlt: " + text("party-hinweis"));
pruefe(el("vergleich-tasten").hidden === true, "Nach der Wahl stehen die Tasten noch da.");
modul.zeigeErgebnis(stand({ ownHigher: false, ownCorrect: true, nextValue: "96 m" }));
pruefe(text("vergleich-frage") === "Big Ben: 96 m", "Der naechste Wert fehlt nach der Runde: " + text("vergleich-frage"));
pruefe(text("party-hinweis").startsWith("✓ Richtig"), "Richtig fehlt: " + text("party-hinweis"));
modul.zeigeErgebnis(stand({ ownHigher: true, ownCorrect: false, nextValue: "96 m", stillIn: false }));
pruefe(text("party-hinweis") === "✗ Falsch – du bist raus.", "Raus fehlt: " + text("party-hinweis"));
modul.zeigeErgebnis(stand({ nextValue: "96 m", stillIn: false }));
pruefe(text("party-hinweis") === "Du bist raus.", "Wer nichts tippte, erfaehrt nicht, dass er raus ist: " + text("party-hinweis"));
modul.zeigeEnde(stand({ nextValue: "96 m", winnerNames: ["Anna", "Bert"] }));
pruefe(text("party-hinweis") === "Am weitesten kam: Anna, Bert", "Die Gewinner fehlen: " + text("party-hinweis"));
pruefe(endeText({ isWinner: true, winnerNames: ["Anna"] }).startsWith("🏆 Du"), "Der eigene Sieg fehlt.");
pruefe(endeText({}) === "Niemand hat eine Runde geschafft.", "Ohne Gewinner fehlt der Satz.");
modul.dispose();
pruefe(uhr.offen() === 0, "Nach dem Aufraeumen laeuft noch eine Uhr.");

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("vergleich: alle Zusicherungen gruen.");
