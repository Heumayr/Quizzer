// Der Publikumsjoker am Telefon des Spielers (E07): Stand, ein Knopf, genau eine Anfrage, danach das Ergebnis als Text.

import { baueDom } from "./dom-ersatz.mjs";

const { wurzel } = baueDom();
const { PublikumsKarte, FRAGEN_TEXT } = await import("../../../LocalBuzzer.Service/wwwroot/JS/publikum.js");

let fehler = 0;

function pruefe(bedingung, satz) {
    if (bedingung) return;
    console.error("ROT: " + satz);
    fehler++;
}

const info = mehr => ({ voted: 0, of: 3, canLook: false, looked: false, rows: [], ...mehr });
const knopf = () => wurzel.querySelector(".publikum-knopf");
const stand = () => wurzel.querySelector(".publikum-stand")?.textContent ?? "";

let anfragen = 0;
let antworte = () => {};
const karte = new PublikumsKarte(wurzel, () => { anfragen++; return new Promise((ja, nein) => { antworte = { ja, nein }; }); });

// --- Ohne Joker gibt es die Karte nicht ---
karte.zeige(null);
pruefe(wurzel.hidden === true && wurzel.children.length === 0, "Ohne Joker steht etwas vom Publikum da.");

// --- Noch keine Stimme: der Knopf ist zu ---
karte.zeige(info());
pruefe(wurzel.hidden === false && stand().includes("0 von 3"), "Der Stand fehlt: " + stand());
pruefe(knopf()?.textContent === FRAGEN_TEXT && knopf().disabled === true, "Der Knopf ist ohne Stimmen offen.");
knopf().click();
pruefe(anfragen === 0, "Ohne Stimmen geht eine Anfrage hinaus.");

// --- Niemand schaut zu: gesagt, nicht „0 von 0" ---
karte.zeige(info({ of: 0 }));
pruefe(stand().includes("niemand"), "Ohne Zuschauer steht da: " + stand());

// --- Zwei schnelle Tipps, eine Anfrage; ein neuer Stand dazwischen oeffnet den Knopf nicht ---
karte.zeige(info({ voted: 2, canLook: true }));
pruefe(knopf().disabled === false, "Mit Stimmen bleibt der Knopf zu.");
knopf().click();
karte.zeige(info({ voted: 3, canLook: true }));
pruefe(knopf().disabled === true, "Waehrend der Anfrage ist der Knopf wieder offen.");
knopf().click();
pruefe(anfragen === 1, "Zwei Tipps, " + anfragen + " Anfragen.");

// --- Fehlgeschlagen: der Knopf geht wieder auf ---
antworte.nein(new Error("weg"));
await new Promise(r => setTimeout(r, 0));
pruefe(knopf()?.disabled === false, "Nach einem Fehler bleibt der Knopf zu.");

// --- Angesehen: Zeilen als Text, kein Knopf mehr ---
karte.zeige(info({ voted: 3, looked: true, rows: [{ key: "A", votes: 1, percent: 33 }, { key: "B", votes: 2, percent: 67 }] }));
const zeilen = wurzel.querySelectorAll(".publikum-anteil").map(z => z.textContent);
pruefe(zeilen.join(" | ") === "A: 33 % (1) | B: 67 % (2)", "Das Ergebnis steht nicht als Text da: " + zeilen.join(" | "));
pruefe(knopf() === null, "Nach dem Blick steht der Knopf noch da.");

if (fehler > 0) {
    console.error(`${fehler} Pruefung(en) rot.`);
    process.exit(1);
}

console.log("publikum.test.mjs: alles gruen");
