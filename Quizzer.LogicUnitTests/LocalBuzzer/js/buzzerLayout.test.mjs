// Das Buzzer-Layout - der Knopf, den die Gaeste am haeufigsten druecken.
//
// Zwei Dinge, die am Abend zaehlen: ein zweiter Druck darf nichts mehr senden, und nach
// einer neuen Runde muss der Knopf wieder gehen.

import { baueDom } from "./dom-ersatz.mjs";

const { wurzel } = baueDom();

// Node bringt ein eigenes navigator mit, das sich nicht ersetzen laesst - nur ergaenzen.
// buzzerLayout ruft navigator.vibrate?.(40), der optionale Aufruf traegt den Fall ohnehin.
if (!globalThis.navigator.vibrate) {
    Object.defineProperty(globalThis.navigator, "vibrate", { value: () => {} });
}

const { BuzzerLayout, NACHZUG_MS } = await import(
    "../../../LocalBuzzer.Service/wwwroot/JS/layouts/buzzerLayout.js");

let fehler = 0;

function pruefe(bedingung, satz) {
    if (bedingung) return;
    console.error("ROT: " + satz);
    fehler++;
}

let gesendet = 0;

const layout = new BuzzerLayout({ buzz: async () => { gesendet++; } });

layout.render(wurzel, { playerName: "Anna", winner: null });

const knopf = () => wurzel.querySelector(".buzz-btn");

pruefe(knopf().textContent === "Gesperrt",
    "Vor der Freigabe steht nicht 'Gesperrt' auf dem Knopf: " + knopf().textContent);

layout.setLocked(false);

pruefe(knopf().disabled === false, "Der Knopf bleibt gesperrt, obwohl die Runde offen ist.");
pruefe(knopf().textContent === "BUZZ", "Der Knopf laedt nicht zum Druecken ein: " + knopf().textContent);

// --- Druecken ---
await layout.press();

pruefe(gesendet === 1, "Der Druck kam nicht beim Server an.");
pruefe(knopf().disabled === true, "Nach dem Druck ist der Knopf noch offen.");

// Ein zweiter Druck darf nichts mehr senden - sonst zaehlt eine Runde zwei Buzzer.
await layout.press();

pruefe(gesendet === 1, "Ein zweiter Druck hat noch einmal gesendet - " + gesendet + " statt 1.");

// --- Der Gewinner steht fest ---
layout.update({ playerName: "Anna", winner: "Bert" });

pruefe(knopf().textContent === "Bert war schneller",
    "Der Knopf sagt nicht, wer schneller war: " + knopf().textContent);

layout.update({ playerName: "Anna", winner: "Anna" });

pruefe(knopf().textContent === "Du bist dran!",
    "Der Gewinner erfaehrt es nicht auf seinem eigenen Telefon: " + knopf().textContent);

// --- Neue Runde ---
layout.update({ playerName: "Anna", winner: null });
layout.setLocked(false);

pruefe(knopf().disabled === false,
    "Nach der neuen Runde bleibt der Knopf gesperrt - der Spieler ist raus.");

pruefe(knopf().textContent === "BUZZ",
    "Nach der neuen Runde steht die alte Beschriftung da: " + knopf().textContent);

await layout.press();

pruefe(gesendet === 2, "In der neuen Runde laesst sich nicht mehr buzzern.");

// --- Der Finger war schon unterwegs (M82): kurz nach dem Gewinner geht noch genau ein Druck hinaus ---
const neueRunde = () => { layout.update({ playerName: "Anna", winner: null }); layout.setLocked(false); };
const gewinnt = name => { layout.update({ playerName: "Anna", winner: name }); layout.setLocked(true); };
const flaeche = wurzel.querySelector(".layout-buzzer");
const finger = () => flaeche.hoerer.pointerdown.forEach(fn => fn({}));
const warte = ms => new Promise(r => setTimeout(r, ms));

neueRunde();
finger();
pruefe(gesendet === 2, "Neben dem offenen Knopf loest die Flaeche den Buzzer aus.");
gewinnt("Bert");
pruefe(knopf().disabled === true && knopf().style.pointerEvents === "none", "Der Knopf sieht offen aus oder verschluckt den Finger.");
await warte(NACHZUG_MS / 2);
finger();
finger();
pruefe(gesendet === 3, "Vom Nachzuegler kamen " + (gesendet - 2) + " statt 1 Druck an.");
pruefe(!knopf().style.pointerEvents, "Der Knopf nimmt danach keinen Finger mehr an.");

neueRunde();
gewinnt("Bert");
await warte(NACHZUG_MS + 50);
finger();
pruefe(gesendet === 3, "Lange nach dem Gewinner geht noch ein Druck hinaus.");

// Wer selbst schon gedrueckt hat, drueckt nicht noch einmal; wer gewonnen hat, auch nicht.
neueRunde();
await layout.press();
gewinnt("Bert");
finger();
pruefe(gesendet === 4, "Nach dem eigenen Druck geht noch einer hinaus.");

neueRunde();
gewinnt("Anna");
finger();
pruefe(gesendet === 4, "Der Gewinner buzzert ein zweites Mal.");

// Die neue Runde beendet die Frist der alten.
neueRunde();
gewinnt("Bert");
neueRunde();
finger();
pruefe(gesendet === 4 && !knopf().style.pointerEvents, "Die Frist der alten Runde laeuft in der neuen weiter.");

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("buzzerLayout: alle Zusicherungen gruen.");
