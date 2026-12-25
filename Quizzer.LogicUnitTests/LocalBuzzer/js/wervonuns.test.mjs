// Minispiel Wer von uns? (M53) am Telefon: Angabe schreiben, danach je Runde ein Tipp. Der eigene Text bleibt nicht stehen.
import { baueDom } from "./dom-ersatz.mjs";
import { baueUhr } from "./uhr-ersatz.mjs";

const { wurzel } = baueDom();
const uhr = baueUhr();

const { WerVonUnsModul, ergebnisText } = await import("../../../LocalBuzzer.Service/wwwroot/JS/minispiele/wervonuns.js");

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
    const modul = new WerVonUnsModul({ timer: uhr.timer, now: uhr.now });
    modul.mount(wurzel);
    modul.setLocked(false);
    return modul;
}

const stand = (mehr = {}) => ({
    durationSeconds: 60, remainingMs: 60000, stage: 1, statement: null, isOwn: false, candidates: [], ownGuess: null,
    authorName: null, ownRight: false, unrecognized: false, ...mehr
});
const namen = [{ id: "a", name: "Anna" }, { id: "b", name: "Bert" }];

// --- Runde 1: die Angabe geht getrimmt und genau einmal hinaus, danach ist das Feld leer ---
let modul = neu();
modul.starte(stand(), senden);
pruefe(text("party-hinweis").includes("gelöscht"), "Dass die Angabe geloescht wird, steht nicht da: " + text("party-hinweis"));
el("party-eingabe").value = "   ";
el("party-haupt").click();
pruefe(gesendet.length === 0, "Eine leere Angabe wurde gesendet.");
el("party-eingabe").value = "  Ich war im Fernsehen ";
el("party-haupt").click();
el("party-haupt").click();
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ statement: "Ich war im Fernsehen" }]), "Nicht genau eine Angabe: " + JSON.stringify(gesendet));
modul.zeigeErgebnis(stand());
pruefe(el("party-eingabe").value === "" && el("party-eingabe").hidden === true, "Der eigene Text steht noch am Telefon.");
modul.dispose();

// --- Raten: Angabe gross, je Mitspieler eine Taste, ein Tipp ---
modul = neu();
modul.starte(stand({ stage: 2, candidates: namen }), senden);
pruefe(text("party-gross") === "…", "Vor der Angabe steht etwas anderes da: " + text("party-gross"));
modul.aktualisiere(stand({ stage: 2, candidates: namen, statement: "Ich war im Fernsehen" }));
pruefe(text("party-gross") === "„Ich war im Fernsehen“", "Die Angabe fehlt: " + text("party-gross"));
pruefe(!text("party-hinweis").includes("Das bist du"), "Ein fremdes Telefon haelt die Angabe fuer die eigene.");
const tasten = alle("party-taste").filter(t => !t.hidden);
pruefe(tasten.map(t => t.textContent).join() === "Anna,Bert", "Die Namen fehlen: " + tasten.map(t => t.textContent).join());
tasten[0].click();
tasten[1].click();
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ guess: "a" }]), "Nicht genau ein Tipp: " + JSON.stringify(gesendet));
modul.dispose();

// --- Der Autor weiss es und tippt zur Tarnung ---
modul = neu();
modul.starte(stand({ stage: 2, candidates: namen, statement: "x1", isOwn: true }), senden);
pruefe(text("party-hinweis").includes("Das bist du! Tippe zur Tarnung"), "Der Autor erfaehrt nicht, was er tun soll: " + text("party-hinweis"));
modul.dispose();

// --- Aufloesung ---
pruefe(ergebnisText({ ownGuess: "Anna" }) === "Dein Tipp: Anna", "Der eigene Tipp fehlt.");
pruefe(ergebnisText({ authorName: "Bert", ownRight: true, ownGuess: "Bert" }) === "✓ Richtig! Das war Bert.", "Richtig fehlt.");
pruefe(ergebnisText({ authorName: "Bert", ownGuess: "Anna" }) === "✗ Daneben. Das war Bert.", "Daneben fehlt.");
pruefe(ergebnisText({ authorName: "Bert" }) === "Das war Bert.", "Ohne Tipp steht ein Vorwurf da.");
pruefe(ergebnisText({ authorName: "Ich", isOwn: true, unrecognized: true }).includes("niemand hat dich erkannt"), "Unerkannt fehlt.");
pruefe(uhr.offen() === 0, "Nach dem Aufraeumen laeuft noch eine Uhr.");

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("wervonuns: alle Zusicherungen gruen.");
