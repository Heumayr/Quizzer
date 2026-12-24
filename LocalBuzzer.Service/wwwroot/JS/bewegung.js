// Die Effekte der Telefonseite: Druckwelle, Konfetti, grosse Countdown-Zahl, Stimmung des Hintergrunds.
//
// Alles hier ist Zier und darf nie im Weg stehen: die Effekte liegen in einer eigenen Ebene ohne Zeigerereignisse,
// niemand wartet auf sie, und ohne Web Animations oder mit "Bewegung reduzieren" passiert schlicht nichts. Bewegt
// werden nur Deckkraft und Transform. Was dauernd laeuft oder am Layout haengt, steht in styles/bewegung.css.

const FARBEN = ["#ffd54a", "#4fc3f7", "#ff6b9d", "#7ee2a8", "#b388ff", "#ffffff"];
const TEILCHEN = 44;

// Tippspiele druecken bis zu 20-mal je Sekunde - mehr Wellen zugleich sieht niemand, sie kosten nur.
const MAX_WELLEN = 8;

let ebene = null;
let wellen = 0;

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

// Konfetti aus der Mitte (oder aus einem Element): hoch, auseinander, dann faellt es.
export function konfetti(quelle) {
    if (!moeglich()) return;

    const feld = quelle?.getBoundingClientRect?.();
    const ort = feld ? { x: feld.left + feld.width / 2, y: feld.top + feld.height / 2 } : mitte();
    const weite = Math.min(globalThis.innerWidth, 700);

    for (let i = 0; i < TEILCHEN; i++) {
        const el = document.createElement("div");
        el.className = "effekt-konfetti";
        el.style.left = `${ort.x}px`;
        el.style.top = `${ort.y}px`;
        el.style.background = FARBEN[i % FARBEN.length];

        const seite = (Math.random() - 0.5) * weite;
        const hoch = -(0.15 + Math.random() * 0.4) * globalThis.innerHeight;
        const tief = globalThis.innerHeight - ort.y + 40;
        const drehung = (Math.random() - 0.5) * 1440;

        spiele(el, [
            { transform: "translate(0, 0) rotate(0deg) scale(0.4)", opacity: 1, easing: "cubic-bezier(0.1, 0.7, 0.4, 1)" },
            { transform: `translate(${seite * 0.8}px, ${hoch}px) rotate(${drehung / 2}deg) scale(1)`, opacity: 1, offset: 0.35, easing: "cubic-bezier(0.5, 0, 0.9, 0.6)" },
            { transform: `translate(${seite}px, ${tief}px) rotate(${drehung}deg) scale(1)`, opacity: 0.7 }
        ], { duration: 1500 + Math.random() * 900 });
    }
}

// "3", "2", "1", "Los!" gross ueber der Seite - der Satz im Minispiel sagt dasselbe, das hier ist fuer die Augen.
export function grosseZahl(text) {
    if (!moeglich()) return;

    const el = document.createElement("div");
    el.className = "effekt-zahl";
    el.textContent = text;

    spiele(el, [
        { transform: "translate(-50%, -50%) scale(2.4)", opacity: 0, easing: "cubic-bezier(0.2, 0.9, 0.3, 1.2)" },
        { transform: "translate(-50%, -50%) scale(1)", opacity: 1, offset: 0.3 },
        { transform: "translate(-50%, -50%) scale(0.95)", opacity: 1, offset: 0.6 },
        { transform: "translate(-50%, -50%) scale(0.6)", opacity: 0 }
    ], { duration: 780 });
}

// Die Stimmung faerbt den Hintergrund (styles/bewegung.css): "ruhe", "bereit", "dran" oder "vorbei".
export function stimmungFuer({ winner, playerName, gesperrt, spielt }) {
    if (winner) return winner === playerName ? "dran" : "vorbei";
    return spielt && !gesperrt ? "bereit" : "ruhe";
}

export function setzeStimmung(name) {
    if (document.body?.dataset) document.body.dataset.stimmung = name;
}
