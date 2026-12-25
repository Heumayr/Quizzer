// Die Effekte der Telefonseite: Druckwelle, Konfetti, grosse Countdown-Zahl, Stimmung des Hintergrunds.
//
// Alles hier ist Zier und darf nie im Weg stehen: die Effekte liegen in einer eigenen Ebene ohne Zeigerereignisse,
// niemand wartet auf sie, und ohne Web Animations oder mit "Bewegung reduzieren" passiert schlicht nichts. Bewegt
// werden nur Deckkraft und Transform. Was dauernd laeuft oder am Layout haengt, steht in styles/bewegung.css.

import { AnimationSchemes } from "./constants.js";

// Je Animationsstil: der Name fuer die CSS (styles/animationsstile.css), die Farben der Teilchen und ihre Flugbahn.
const STILE = new Map([
    [AnimationSchemes.Party, { name: "party", farben: ["#ffd54a", "#4fc3f7", "#ff6b9d", "#7ee2a8", "#b388ff", "#ffffff"], anzahl: 44, bahn: wurf }],
    [AnimationSchemes.DarkFantasy, { name: "fantasy", farben: ["#ff7a1a", "#ffb347", "#ff4d1a", "#ffd9a0", "#c1121f"], anzahl: 60, bahn: glut }],
    [AnimationSchemes.Neon, { name: "neon", farben: ["#00f0ff", "#ff2bd6", "#b6ff00", "#ffffff"], anzahl: 44, bahn: explosion }],
    [AnimationSchemes.Elegant, { name: "elegant", farben: ["#e8c87a", "#f6e7bd", "#c9a24b"], anzahl: 30, bahn: staub }],
    [AnimationSchemes.ShadowRift, { name: "schatten", farben: ["#ff2a4a", "#7a2ce0", "#ffd4e0", "#b3123a", "#3a2f4a"], anzahl: 46, bahn: bersten }],
    [AnimationSchemes.StarCathedral, { name: "kathedrale", farben: ["#ffecbe", "#e2a848", "#ffb04a"], anzahl: 36, bahn: strahlen }]
]);

let stil = STILE.get(AnimationSchemes.DarkFantasy);

// Tippspiele druecken bis zu 20-mal je Sekunde - mehr Wellen zugleich sieht niemand, sie kosten nur.
const MAX_WELLEN = 8;

let ebene = null;
let wellen = 0;

// Eine unbekannte Zahl (neuere Fassung am PC) bekommt den Auslieferungsstand, nie eine Seite ohne Stil.
export function setzeStil(schema) {
    stil = STILE.get(schema) ?? STILE.get(AnimationSchemes.DarkFantasy);
    if (document.documentElement?.dataset) document.documentElement.dataset.stil = stil.name;
}

export function reduziert() {
    return globalThis.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches === true;
}

function holeEbene() {
    if (ebene) return ebene;

    ebene = document.createElement("div");
    ebene.className = "effekt-ebene";
    ebene.setAttribute("aria-hidden", "true");
    document.body.appendChild(ebene);
    return ebene;
}

function moeglich() {
    return !!document.body && typeof globalThis.Element?.prototype?.animate === "function" && !reduziert();
}

// Ein Element fuer genau eine Animation: haengt sich ein, laeuft, raeumt sich weg.
function spiele(el, bilder, optionen, danach) {
    holeEbene().appendChild(el);

    const ende = () => {
        el.remove();
        danach?.();
    };

    const lauf = el.animate(bilder, { fill: "both", ...optionen });
    lauf.onfinish = ende;
    lauf.oncancel = ende;
}

function mitte() {
    return { x: globalThis.innerWidth / 2, y: globalThis.innerHeight / 2 };
}

// Die Druckwelle unter dem Finger. Ein Tastendruck hat keine Stelle - dann aus der Mitte.
export function welle(ereignis, { gross = false } = {}) {
    if (!moeglich() || wellen >= MAX_WELLEN) return;

    const ort = Number.isFinite(ereignis?.clientX) ? { x: ereignis.clientX, y: ereignis.clientY } : mitte();

    const el = document.createElement("div");
    el.className = "effekt-welle";
    el.style.left = `${ort.x}px`;
    el.style.top = `${ort.y}px`;

    wellen++;
    spiele(el, [
        { transform: "translate(-50%, -50%) scale(0.2)", opacity: 0.9 },
        { transform: `translate(-50%, -50%) scale(${gross ? 9 : 2.4})`, opacity: 0 }
    ], { duration: gross ? 650 : 380, easing: "cubic-bezier(0.15, 0.7, 0.3, 1)" }, () => { wellen--; });
}

// Der Jubel fuer den Sieger, aus der Mitte oder aus einem Element: Konfetti, Glut, Splitter oder Goldstaub - je nach Stil.
export function konfetti(quelle) {
    if (!moeglich()) return;

    const feld = quelle?.getBoundingClientRect?.();
    const ort = feld ? { x: feld.left + feld.width / 2, y: feld.top + feld.height / 2 } : mitte();

    for (let i = 0; i < stil.anzahl; i++) {
        const { x, y, bilder, optionen } = stil.bahn(ort);

        const el = document.createElement("div");
        el.className = "effekt-konfetti";
        el.style.left = `${x}px`;
        el.style.top = `${y}px`;
        el.style.color = stil.farben[i % stil.farben.length];

        spiele(el, bilder, optionen);
    }
}

const zufall = (von, bis) => von + Math.random() * (bis - von);

// Party: hoch, auseinander, dann faellt es.
function wurf(ort) {
    const seite = zufall(-0.5, 0.5) * Math.min(globalThis.innerWidth, 700);
    const hoch = -zufall(0.15, 0.55) * globalThis.innerHeight;
    const tief = globalThis.innerHeight - ort.y + 40;
    const drehung = zufall(-720, 720);

    return {
        ...ort,
        bilder: [
            { transform: "translate(0, 0) rotate(0deg) scale(0.4)", opacity: 1, easing: "cubic-bezier(0.1, 0.7, 0.4, 1)" },
            { transform: `translate(${seite * 0.8}px, ${hoch}px) rotate(${drehung / 2}deg) scale(1)`, opacity: 1, offset: 0.35, easing: "cubic-bezier(0.5, 0, 0.9, 0.6)" },
            { transform: `translate(${seite}px, ${tief}px) rotate(${drehung}deg) scale(1)`, opacity: 0.7 }
        ],
        optionen: { duration: zufall(1500, 2400) }
    };
}

// Dark Fantasy: Glut steigt vom unteren Rand auf und verglimmt.
function glut() {
    const hoch = -zufall(0.45, 1.05) * globalThis.innerHeight;
    const wehen = zufall(-70, 70);

    return {
        x: Math.random() * globalThis.innerWidth,
        y: globalThis.innerHeight + 10,
        bilder: [
            { transform: "translate(0, 0) scale(1.3)", opacity: 0 },
            { transform: `translate(${wehen}px, ${hoch * 0.3}px) scale(1.1)`, opacity: 1, offset: 0.25 },
            { transform: `translate(${-wehen * 0.6}px, ${hoch * 0.7}px) scale(0.8)`, opacity: 0.8, offset: 0.65 },
            { transform: `translate(${wehen}px, ${hoch}px) scale(0.2)`, opacity: 0 }
        ],
        optionen: { duration: zufall(1500, 3000), delay: zufall(0, 700) }
    };
}

// Neon: Splitter fliegen geradeaus nach aussen, schnell und kurz.
function explosion(ort) {
    const winkel = zufall(0, 360);
    const weit = zufall(0.35, 0.8) * Math.max(globalThis.innerWidth, globalThis.innerHeight);

    return {
        ...ort,
        bilder: [
            { transform: `rotate(${winkel}deg) translateX(0) scaleX(0.4)`, opacity: 1 },
            { transform: `rotate(${winkel}deg) translateX(${weit * 0.7}px) scaleX(2.4)`, opacity: 1, offset: 0.4 },
            { transform: `rotate(${winkel}deg) translateX(${weit}px) scaleX(0.3)`, opacity: 0 }
        ],
        optionen: { duration: zufall(500, 950), easing: "cubic-bezier(0.1, 0.8, 0.3, 1)" }
    };
}

// Elegant: Goldstaub sinkt langsam.
function staub() {
    const seite = zufall(-40, 40);
    const tief = zufall(0.4, 0.95) * globalThis.innerHeight;

    return {
        x: Math.random() * globalThis.innerWidth,
        y: -10,
        bilder: [
            { transform: "translate(0, 0)", opacity: 0 },
            { transform: `translate(${seite}px, ${tief * 0.35}px)`, opacity: 0.95, offset: 0.3 },
            { transform: `translate(0, ${tief}px)`, opacity: 0 }
        ],
        optionen: { duration: zufall(2400, 4000), delay: zufall(0, 600) }
    };
}

// Schattenriss: Steinsplitter bersten heraus, werden langsam und versinken.
function bersten(ort) {
    const winkel = zufall(0, 2 * Math.PI);
    const weit = zufall(0.18, 0.55) * Math.max(globalThis.innerWidth, globalThis.innerHeight);
    const x = Math.cos(winkel) * weit;
    const y = Math.sin(winkel) * weit;
    const drehung = zufall(-260, 260);

    return {
        ...ort,
        bilder: [
            { transform: "translate(0, 0) rotate(0deg) scale(0.3)", opacity: 1, easing: "cubic-bezier(0.05, 0.9, 0.2, 1)" },
            { transform: `translate(${x}px, ${y}px) rotate(${drehung}deg) scale(1.2)`, opacity: 1, offset: 0.55 },
            { transform: `translate(${x}px, ${y + 90}px) rotate(${drehung * 1.2}deg) scale(0.5)`, opacity: 0 }
        ],
        optionen: { duration: zufall(1100, 1900) }
    };
}

// Sternenkathedrale: Lichtstriche in zwoelf festen Richtungen, wie die Fensterrose.
function strahlen(ort) {
    const winkel = Math.floor(zufall(0, 12)) * 30;
    const weit = zufall(0.3, 0.75) * Math.max(globalThis.innerWidth, globalThis.innerHeight);

    return {
        ...ort,
        bilder: [
            { transform: `rotate(${winkel}deg) translateX(40px) scaleX(0.2)`, opacity: 0 },
            { transform: `rotate(${winkel}deg) translateX(${weit * 0.5}px) scaleX(1)`, opacity: 0.9, offset: 0.4 },
            { transform: `rotate(${winkel}deg) translateX(${weit}px) scaleX(0.6)`, opacity: 0 }
        ],
        optionen: { duration: zufall(1500, 2600), delay: zufall(0, 700), easing: "ease-out" }
    };
}

const mittig = (rest, opacity, mehr) => ({ transform: `translate(-50%, -50%) ${rest}`, opacity, ...mehr });

// Kuerzer als der Sekundentakt - die naechste Zahl kommt sonst auf die alte.
const ZAHL = {
    party: { ms: 780, bilder: [mittig("scale(2.4)", 0, { easing: "cubic-bezier(0.2, 0.9, 0.3, 1.2)" }), mittig("scale(1)", 1, { offset: 0.3 }), mittig("scale(0.95)", 1, { offset: 0.6 }), mittig("scale(0.6)", 0)] },
    fantasy: { ms: 950, bilder: [mittig("scale(1.35)", 0), mittig("scale(1.06)", 1, { offset: 0.35 }), mittig("scale(1)", 1, { offset: 0.65 }), mittig("translateY(-46px) scale(0.98)", 0)] },
    neon: { ms: 700, bilder: [mittig("translateX(-22px)", 0), mittig("translateX(14px)", 1, { offset: 0.08 }), mittig("translateX(-8px)", 0.25, { offset: 0.16 }), mittig("translateX(0)", 1, { offset: 0.24 }), mittig("scaleY(1)", 1, { offset: 0.8 }), mittig("scaleY(0.02)", 0)] },
    elegant: { ms: 950, bilder: [mittig("scale(0.94)", 0), mittig("scale(1)", 1, { offset: 0.4 }), mittig("scale(1)", 1, { offset: 0.6 }), mittig("scale(1.04)", 0)] },
    schatten: { ms: 850, bilder: [mittig("scale(0.04, 1.5)", 0), mittig("scale(1.12, 1)", 1, { offset: 0.22 }), mittig("scale(1)", 1, { offset: 0.65 }), mittig("scale(0.04, 1.5)", 0)] },
    kathedrale: { ms: 950, bilder: [mittig("scale(1.9)", 0, { easing: "cubic-bezier(0.6, 0, 0.9, 0.6)" }), mittig("scale(1)", 1, { offset: 0.3 }), mittig("scale(1)", 1, { offset: 0.75 }), mittig("scale(1)", 0)] }
};

// "3", "2", "1", "Los!" gross ueber der Seite - der Satz im Minispiel sagt dasselbe, das hier ist fuer die Augen.
export function grosseZahl(text) {
    if (!moeglich()) return;

    const el = document.createElement("div");
    el.className = "effekt-zahl";
    el.textContent = text;

    const { bilder, ms } = ZAHL[stil.name];
    spiele(el, bilder, { duration: ms });
}

// Die Stimmung faerbt den Hintergrund (styles/bewegung.css): "ruhe", "bereit", "dran" oder "vorbei".
export function stimmungFuer({ winner, playerName, gesperrt, spielt }) {
    if (winner) return winner === playerName ? "dran" : "vorbei";
    return spielt && !gesperrt ? "bereit" : "ruhe";
}

export function setzeStimmung(name) {
    if (document.body?.dataset) document.body.dataset.stimmung = name;
}
