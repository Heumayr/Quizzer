// Minispiel Hochstapler (M53) am Telefon: wer den Begriff bekommt und wer nicht, eine Abgabe je Phase, Aufloesung in Worten.
import { baueDom } from "./dom-ersatz.mjs";
import { baueUhr } from "./uhr-ersatz.mjs";

const { wurzel } = baueDom();
const uhr = baueUhr();

const { HochstaplerModul, endeText } = await import("../../../LocalBuzzer.Service/wwwroot/JS/minispiele/hochstapler.js");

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
    const modul = new HochstaplerModul({ timer: uhr.timer, now: uhr.now });
    modul.mount(wurzel);
    modul.setLocked(false);
    return modul;
}

const stand = (mehr = {}) => ({
    durationSeconds: 180, remainingMs: 90000, stage: 1, isImpostor: false, term: "Leuchtturm", candidates: [], ownSuspect: null,
    impostorName: null, solution: null, caught: false, isWinner: false, ...mehr
});
const namen = [{ id: "a", name: "Anna" }, { id: "b", name: "Bert" }];

// --- Phase 1: der Begriff steht da, "bereit" geht genau einmal hinaus ---
let modul = neu();
modul.starte(stand({ term: null }), senden);
pruefe(text("party-gross") === "…", "Vor dem Begriff steht etwas anderes da: " + text("party-gross"));
modul.aktualisiere(stand());
pruefe(text("party-gross") === "Leuchtturm", "Der Begriff fehlt: " + text("party-gross"));
pruefe(text("party-stand") === "Phase 1: reden · Noch 90 s", "Phase oder Restzeit fehlen: " + text("party-stand"));
el("party-haupt").click();
el("party-haupt").click();
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ ready: true }]), "Bereit geht nicht genau einmal hinaus: " + JSON.stringify(gesendet));
modul.zeigeErgebnis(stand());
pruefe(text("party-gross") === "Leuchtturm", "Nach dem Bereit ist der Begriff weg, obwohl noch geredet wird.");
pruefe(el("party-haupt").hidden === true, "Nach dem Bereit steht die Taste noch da.");
modul.dispose();
pruefe(text("party-gross") === "", "Nach dem Ende steht der Begriff noch am Telefon.");

// --- Der Hochstapler erfaehrt seine Rolle; geraet doch ein Begriff in seinen Stand, zeigt ihn das Telefon nicht ---
modul = neu();
modul.starte(stand({ isImpostor: true, term: "Leuchtturm" }), senden);
pruefe(text("party-gross") === "Du bist der Hochstapler!", "Die Rolle fehlt: " + text("party-gross"));
pruefe(!text("party-text").includes("Leuchtturm"), "Der Hochstapler liest den Begriff.");
modul.dispose();

// --- Phase 2: je Mitspieler eine Taste, ein Verdacht; die Tasten bleiben bei einem neuen Stand dieselben ---
modul = neu();
modul.starte(stand({ stage: 2, candidates: namen }), senden);
const tasten = alle("party-taste").filter(t => !t.hidden);
pruefe(tasten.map(t => t.textContent).join() === "Anna,Bert", "Die Namen fehlen: " + tasten.map(t => t.textContent).join());
modul.aktualisiere(stand({ stage: 2, candidates: namen }));
pruefe(alle("party-taste").includes(tasten[1]), "Ein neuer Stand tauscht die Tasten unter dem Finger aus.");
tasten[1].click();
tasten[0].click();
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ suspect: "b" }]), "Nicht genau ein Verdacht: " + JSON.stringify(gesendet));
modul.zeigeErgebnis(stand({ stage: 2, ownSuspect: "Bert" }));
pruefe(text("party-hinweis") === "Dein Verdacht: Bert", "Der eigene Verdacht fehlt: " + text("party-hinweis"));
modul.dispose();

// --- Gesperrt sendet nichts ---
modul = neu();
modul.setLocked(true);
modul.starte(stand(), senden);
el("party-haupt").click();
pruefe(gesendet.length === 0, "Ein gesperrtes Telefon sendet.");
modul.dispose();

// --- Die Aufloesung ---
const aus = { impostorName: "Bert", solution: "Leuchtturm" };
pruefe(endeText({ ...aus, isWinner: true, ownSuspect: "Bert" }) === "✓ Richtig erkannt! Es war Bert. Der Begriff war „Leuchtturm“.", "Erkannt: " + endeText({ ...aus, isWinner: true }));
pruefe(endeText({ ...aus, ownSuspect: "Anna" }).startsWith("✗ Daneben."), "Daneben fehlt.");
pruefe(endeText(aus).startsWith("Es war Bert."), "Ohne Stimme steht kein Vorwurf da: " + endeText(aus));
pruefe(endeText({ ...aus, isImpostor: true, isWinner: true }).startsWith("✓ Du bist davongekommen!"), "Davongekommen fehlt.");
pruefe(endeText({ ...aus, isImpostor: true, caught: true }).startsWith("✗ Sie haben dich entlarvt."), "Entlarvt fehlt.");
pruefe(endeText({ isImpostor: true }) === "Das Minispiel ist vorbei.", "Nach einem Abbruch steht eine Aufloesung da.");
pruefe(uhr.offen() === 0, "Nach dem Aufraeumen laeuft noch eine Uhr.");

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("hochstapler: alle Zusicherungen gruen.");
