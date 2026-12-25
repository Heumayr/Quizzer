// „Wo ist das?" (M54): auf ein Bild tippen statt schreiben.

import { baueDom } from "./dom-ersatz.mjs";

const { wurzel } = baueDom();

const { InputLayout } = await import(
    "../../../LocalBuzzer.Service/wwwroot/JS/layouts/inputLayout.js");

let fehler = 0;

function pruefe(bedingung, satz) {
    if (bedingung) return;
    console.error("ROT: " + satz);
    fehler++;
}

function zustand(resetCount, info = {}, gesperrt = false) {
    return {
        resetCount,
        currentLayoutLocked: gesperrt,
        allLocked: false,
        layoutInfo: { questionId: "q", inputType: "pin", placeholder: "Tippt auf die Stelle", imageUrl: "/fragebild/a", ...info }
    };
}

const gesendet = [];
const layout = new InputLayout({ submitInput: async p => { gesendet.push(p.value); } });
layout.render(wurzel, zustand(1));

const teil = klasse => wurzel.querySelector("." + klasse);
teil("bildtipp-bild").getBoundingClientRect = () => ({ left: 10, top: 20, width: 200, height: 100 });

pruefe(teil("bildtipp").hidden === false, "Das Bild fehlt.");
pruefe(teil("bildtipp-bild").getAttribute("src") === "/fragebild/a", "Das Bild zeigt nicht auf die Adresse des Servers.");
pruefe(teil("input-field").hidden === true, "Neben dem Bild steht ein Eingabefeld.");
pruefe(teil("bildtipp-marke").hidden === true, "Vor dem ersten Tippen steht schon eine Marke.");

// --- Ohne Punkt geht nichts ab ---
await layout.handleCommitClick();
pruefe(gesendet.length === 0, "Ohne Punkt ging etwas ab: " + gesendet);

// --- Der Punkt ist ein Anteil des Bildes, nicht des Bildschirms ---
layout.bild.tippe({ clientX: 60, clientY: 95 });
pruefe(teil("bildtipp-marke").hidden === false, "Nach dem Tippen fehlt die Marke.");
pruefe(teil("bildtipp-marke").style.left === "25%" && teil("bildtipp-marke").style.top === "75%",
    "Die Marke sitzt falsch: " + JSON.stringify(teil("bildtipp-marke").style));
await layout.handleCommitClick();
pruefe(gesendet[0] === "0.2500;0.7500", "Gesendet wurde " + gesendet[0]);
pruefe(teil("input-submitted").textContent.startsWith("Abgegeben: Punkt gesetzt"), "Die Abgabezeile zeigt Zahlen: " + teil("input-submitted").textContent);

// --- Neben dem Bild bleibt der Punkt am Rand ---
layout.bild.tippe({ clientX: 500, clientY: 0 });
pruefe(layout.bild.wert === "1.0000;0.0000", "Der Punkt liegt ausserhalb: " + layout.bild.wert);

// --- Mit den Pfeiltasten ---
layout.bild.taste({ key: "ArrowLeft", preventDefault() { } });
pruefe(layout.bild.wert === "0.9800;0.0000", "Die Pfeiltaste verschiebt nicht: " + layout.bild.wert);

// --- Gesperrt nimmt es nichts an ---
layout.update(zustand(1, {}, true));
layout.bild.tippe({ clientX: 60, clientY: 95 });
pruefe(layout.bild.wert === "0.9800;0.0000", "Gesperrt laesst sich der Punkt noch versetzen.");

// --- Neue Runde: der Punkt ist weg, das Bild bleibt ---
layout.update(zustand(2));
pruefe(layout.bild.wert === "" && teil("bildtipp-marke").hidden === true, "Der Punkt ueberlebt das Zuruecksetzen.");
pruefe(teil("bildtipp-bild").getAttribute("src") === "/fragebild/a", "Das Bild ist nach dem Zuruecksetzen weg.");

// --- Die naechste Frage ist wieder eine zum Schreiben ---
layout.update(zustand(3, { inputType: "text", imageUrl: null, questionId: "r" }));
pruefe(teil("bildtipp").hidden === true, "Das Bild der alten Frage bleibt stehen.");
pruefe(teil("input-field").hidden === false, "Das Eingabefeld fehlt.");
teil("input-field").value = "Wien";
await layout.handleCommitClick();
pruefe(gesendet.at(-1) === "Wien", "Der Text geht nicht ab: " + gesendet.at(-1));

if (fehler > 0) {
    console.error(`${fehler} Zusicherung(en) rot.`);
    process.exit(1);
}

console.log("bildtipp: alle Zusicherungen gruen.");
