import { konfetti, welle } from "../bewegung.js";

// So lange zaehlt nach dem Buzzern eines anderen noch ein Druck: der Finger war schon unterwegs. Der Server meldet ihn dem
// Spielleiter als "0,12 s dahinter" (M82) - ohne die Frist kaeme fast nie einer an. Der Knopf selbst ist da schon gesperrt
// und sieht auch so aus; ein gesperrter Knopf verschluckt den Finger, deshalb nimmt ihn die Flaeche dahinter an.
export const NACHZUG_MS = 500;

export class BuzzerLayout {
    constructor(actions) {
        this.actions = actions;
        this.root = null;
        this.btn = null;
        this.locked = true;
        this.nachzug = null;
        this.context = null;
        this.onPointerDown = this.onPointerDown.bind(this);
        this.onKeyDown = this.onKeyDown.bind(this);
        this.onNachzug = this.onNachzug.bind(this);
    }

    render(host, context) {
        const root = document.createElement("div");
        root.className = "layout layout-buzzer";

        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "buzz-btn";
        btn.id = "buzz_btn";

        root.appendChild(btn);
        host.appendChild(root);

        this.root = root;
        this.btn = btn;
        // Dasselbe Objekt rendert bei jeder Frage neu - der Gewinner der letzten gehoert nicht dazu.
        this.context = null;
        // pointerdown statt click: der Buzzer reagiert beim Druecken, nicht erst beim Loslassen.
        btn.addEventListener("pointerdown", this.onPointerDown);
        btn.addEventListener("keydown", this.onKeyDown);
        root.addEventListener("pointerdown", this.onNachzug);

        this.update(context);
    }

    update(context) {
        const vorher = this.context;
        this.context = context ?? this.context;
        this.refreshLabel();

        if (!this.context?.winner) this.schliesseNachzug();
        else if (vorher && !vorher.winner && this.zustand() === "vorbei" && !this.btn.disabled) {
            this.nachzug = setTimeout(() => this.schliesseNachzug(), NACHZUG_MS);
            this.btn.style.pointerEvents = "none";
        }

        // Gefeiert wird nur der Wechsel - wer mit feststehendem Gewinner wieder verbindet, bekommt kein Konfetti.
        if (vorher && !vorher.winner && this.zustand() === "dran") konfetti(this.btn);
    }

    setLocked(locked) {
        this.locked = !!locked;
        if (this.btn) {
            this.btn.disabled = this.locked;
        }
        this.refreshLabel();
    }

    schliesseNachzug() {
        if (this.nachzug === null) return;

        clearTimeout(this.nachzug);
        this.nachzug = null;
        this.btn.style.pointerEvents = "";
    }

    onNachzug() {
        if (this.nachzug === null) return;

        this.schliesseNachzug();
        this.actions.buzz().catch(() => { /* gemeldet hat es schon index.js */ });
    }

    refreshLabel() {
        if (!this.btn) return;
        this.btn.textContent = this.buildLabel();
        this.btn.dataset.zustand = this.zustand();
    }

    // Fuer die CSS (styles/bewegung.css) - die Beschriftung sagt dasselbe in Worten.
    zustand() {
        const winner = this.context?.winner ?? null;
        if (winner) return winner === this.context?.playerName ? "dran" : "vorbei";
        return this.locked ? "gesperrt" : "bereit";
    }

    buildLabel() {
        const winner = this.context?.winner ?? null;
        if (winner) {
            return winner === this.context?.playerName
                ? "Du bist dran!"
                : `${winner} war schneller`;
        }
        return this.locked ? "Gesperrt" : "BUZZ";
    }

    onPointerDown(e) {
        if (e.button > 0) return;
        this.press(e);
    }

    onKeyDown(e) {
        if (e.key !== "Enter" && e.key !== " ") return;
        e.preventDefault();
        if (e.repeat) return;
        this.press();
    }

    async press(ereignis) {
        if (!this.btn || this.btn.disabled) return;

        // Lokale Sperre sofort, bevor der Aufruf rausgeht - ein zweiter Druck darf nichts mehr senden.
        this.btn.disabled = true;
        navigator.vibrate?.(40);
        welle(ereignis, { gross: true });

        try {
            await this.actions.buzz();
        } catch {
            // Fehler hat index.js schon gemeldet; nur die lokale Sperre auf den Serverstand zuruecksetzen.
            this.btn.disabled = this.locked;
        }
    }

    dispose() {
        this.schliesseNachzug();
        if (this.btn) {
            this.btn.removeEventListener("pointerdown", this.onPointerDown);
            this.btn.removeEventListener("keydown", this.onKeyDown);
        }
    }
}
