// Minispiel Montagsmaler (M53) am Telefon: nur der Maler hat ein Blatt; Striche gehen gebuendelt hinaus, das Bild kommt nach dem Verbinden zurueck.
import { baueDom } from "./dom-ersatz.mjs";
import { baueUhr } from "./uhr-ersatz.mjs";

const { wurzel } = baueDom();
const uhr = baueUhr();

const { MalerModul } = await import("../../../LocalBuzzer.Service/wwwroot/JS/minispiele/maler.js");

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
    const modul = new MalerModul({ timer: uhr.timer, now: uhr.now });
    modul.mount(wurzel);
    modul.setLocked(false);
    return modul;
}

const runde = (mehr = {}) => ({
    durationSeconds: 90, remainingMs: 90000, explainerName: "Anna", isExplainer: false, term: null, lastWrong: false,
    solution: null, solverName: null, isSolver: false, ...mehr
});
const stand = (r = {}, mehr = {}) => ({ round: runde(r), strokeCount: 0, strokes: [], ...mehr });
const MALER = { isExplainer: true, term: "Leuchtturm" };

// Das Blatt ist am Telefon 500 breit und 375 hoch, also genau halb so gross wie die gedachte Flaeche.
const zeiger = (name, x, y, pointerId = 1) => {
    const blatt = el("maler-blatt");
    blatt.getBoundingClientRect = () => ({ left: 10, top: 20, width: 500, height: 375 });
    blatt.hoerer[name].forEach(f => f({ clientX: 10 + x, clientY: 20 + y, pointerId, preventDefault() { } }));
};
const taste = (teil) => alle("maler-taste").find(t => t.textContent.includes(teil));

// --- Wer raet, hat kein Blatt und liest "malt" ---
let modul = neu();
modul.starte(stand(), senden);
pruefe(el("maler-malen").hidden === true, "Wer raet, bekommt ein Blatt.");
pruefe(text("baer-hinweis") === "Anna malt – tippe den Begriff und dann ✓.", "Der Auftrag passt nicht: " + text("baer-hinweis"));
el("baer-eingabe").value = "Turm";
el("baer-senden").click();
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ guess: "Turm" }]), "Der Rateversuch fehlt: " + JSON.stringify(gesendet));
zeiger("pointerdown", 1, 1);
uhr.vor(200);
pruefe(gesendet.length === 1, "Wer raet, malt.");
modul.dispose();

// --- Der Maler: Begriff, Blatt, ein Strich in Buendeln unter derselben Nummer ---
modul = neu();
modul.starte(stand(MALER), senden);
pruefe(text("baer-begriff") === "Leuchtturm" && el("maler-malen").hidden === false, "Der Maler sieht Begriff oder Blatt nicht.");
zeiger("pointerdown", 0, 0);
zeiger("pointermove", 10, 20);
pruefe(gesendet.length === 0, "Jeder Punkt geht einzeln hinaus.");
uhr.vor(100);
zeiger("pointermove", 600, 20);
zeiger("pointermove", 50, 50, 2);
zeiger("pointerup", 600, 20);
pruefe(JSON.stringify(gesendet) === JSON.stringify([
    { stroke: 1, color: 0, width: 0, points: [0, 0, 20, 40] },
    { stroke: 1, color: 0, width: 0, points: [1000, 40] }
]), "Der Strich kommt anders an (ein zweiter Finger malt nicht mit, ausserhalb zaehlt der Rand): " + JSON.stringify(gesendet));

// --- Farbe, Staerke, Radierer ---
gesendet = [];
alle("maler-farbe")[1].click();
pruefe(alle("maler-farbe")[1].textContent === "✓" && alle("maler-farbe")[0].textContent === "", "Die gewaehlte Farbe traegt keinen Haken.");
taste("Fein").click();
zeiger("pointerdown", 5, 5);
zeiger("pointerup", 5, 5);
taste("Radierer").click();
zeiger("pointerdown", 5, 5);
zeiger("pointerup", 5, 5);
pruefe(gesendet.map(g => `${g.stroke}/${g.color}/${g.width}`).join() === "2/1/1,3/6/2", "Farbe oder Staerke stimmen nicht: " + JSON.stringify(gesendet));

// --- Zurueck und Leeren: Leeren erst beim zweiten Tipp ---
gesendet = [];
taste("Zurück").click();
taste("Leeren").click();
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ undo: true }]), "Ein Tipp loescht schon alles: " + JSON.stringify(gesendet));
taste("Wirklich").click();
pruefe(gesendet.at(-1).clear === true, "Der zweite Tipp loescht nicht.");
gesendet = [];
taste("Zurück").click();
pruefe(gesendet.length === 0, "Auf einem leeren Blatt geht noch ein Zurueck hinaus.");

// --- Nach dem Leeren bleibt die Nummer steigend ---
zeiger("pointerdown", 5, 5);
zeiger("pointerup", 5, 5);
pruefe(gesendet[0].stroke === 4, "Die Strichnummer beginnt von vorn: " + gesendet[0].stroke);
modul.zeigeErgebnis(stand({ ...MALER, term: null, solution: "Leuchtturm", solverName: "Bert" }));
pruefe(text("baer-hinweis") === "Gesucht war „Leuchtturm“. Bert hat es erraten." && el("maler-malen").hidden === true, "Die Aufloesung fehlt.");
modul.dispose();

// --- Neu verbunden: das Bild wird geholt, bis dahin nicht gemalt, danach mit der naechsten Nummer ---
modul = neu();
modul.starte(stand(MALER, { strokeCount: 2 }), senden);
pruefe(JSON.stringify(gesendet) === JSON.stringify([{ load: true }]), "Das Bild wird nicht geholt: " + JSON.stringify(gesendet));
zeiger("pointerdown", 5, 5);
pruefe(modul.striche.length === 0, "Vor dem Laden wird schon gemalt.");
modul.aktualisiere(stand(MALER, { strokeCount: 2, strokes: [
    { number: 1, color: 0, width: 0, points: [1, 2] }, { number: 7, color: 3, width: 1, points: [3, 4, 5, 6] }] }));
pruefe(modul.striche.length === 2, "Das geladene Bild fehlt.");
zeiger("pointerdown", 5, 5);
zeiger("pointerup", 5, 5);
pruefe(gesendet.at(-1).stroke === 8, "Nach dem Laden faengt die Nummer falsch an: " + gesendet.at(-1).stroke);
modul.dispose();

// --- Zeit um: kein Strich mehr ---
modul = neu();
modul.starte(stand({ ...MALER, remainingMs: 1000 }), senden);
uhr.vor(1500);
zeiger("pointerdown", 5, 5);
uhr.vor(200);
pruefe(gesendet.length === 0, "Nach der Zeit wird noch gemalt.");
modul.dispose();
pruefe(uhr.offen() === 0, "Nach dem Aufraeumen laeuft noch eine Uhr.");

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("maler: alle Zusicherungen gruen.");
