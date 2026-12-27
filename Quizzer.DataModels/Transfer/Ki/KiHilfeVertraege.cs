namespace Quizzer.DataModels.Transfer.Ki
{
    /// <summary>
    /// Wobei die KI hilft, außer ganze Fragen zu entwerfen (M81). Jede Art hat ihren eigenen kurzen Auftrag und liefert nur
    /// die Felder der <see cref="KiHilfeAntwort"/>, die sie nennt. Neue Arten am Ende anfügen - die Zahl geht an den Server.
    /// </summary>
    public enum KiHilfeArt
    {
        /// <summary>Fakten, Eindeutigkeit, Schwierigkeit: <see cref="KiHilfeAntwort.Befunde"/> und <see cref="KiHilfeAntwort.Einschaetzungen"/>.</summary>
        FragePruefen = 0,

        /// <summary>Eine Frage nach einem Wunsch ändern: <see cref="KiHilfeAntwort.Entwurf"/> und <see cref="KiHilfeAntwort.Text"/>.</summary>
        FrageUeberarbeiten = 1,

        /// <summary>Themen für einen Abend: <see cref="KiHilfeAntwort.Themen"/>.</summary>
        Themen = 2,

        /// <summary>Das ganze Spielfeld auf einmal: Doppeltes, Verräterisches, Balance. <see cref="KiHilfeAntwort.Befunde"/> und <see cref="KiHilfeAntwort.Text"/>.</summary>
        SpielPruefen = 3,

        /// <summary>Eine Anweisung zum Spielfeld in Schritte zerlegen: <see cref="KiHilfeAntwort.Schritte"/> und <see cref="KiHilfeAntwort.Text"/>.</summary>
        SpielAnweisung = 4,

        /// <summary>Während der Frage: gelten diese Antworten? <see cref="KiHilfeAntwort.Urteile"/> zu <see cref="KiHilfeAnfrage.Antworten"/>.</summary>
        AntwortWerten = 5,

        /// <summary>Ein Hinweis mehr, wenn niemand weiterkommt: <see cref="KiHilfeAntwort.Text"/>. Was schon gesagt wurde, steht im Stand.</summary>
        Zusatzhinweis = 6,

        /// <summary>Etwas Überraschendes zur Auflösung: <see cref="KiHilfeAntwort.Text"/>.</summary>
        Wissenswertes = 7,

        /// <summary>Ein Text zum Vorlesen, Anlass und Ton in der Anweisung, der Punktestand im Stand: <see cref="KiHilfeAntwort.Text"/>.</summary>
        Moderation = 8,

        /// <summary>Eine Schätzfrage gegen den Gleichstand: <see cref="KiHilfeAntwort.Entwurf"/>.</summary>
        Stechfrage = 9,
    }

    /// <summary>Was ein Mitspieler geantwortet hat. Die Kennung ist eine Nummer - wer es war, geht die KI nichts an.</summary>
    public sealed record KiSpielerantwort(string Kennung, string Text);

    public enum KiAntworturteil
    {
        Gilt = 0,
        Grenzfall = 1,
        GiltNicht = 2,
    }

    /// <summary>Ob eine Antwort gilt. Gewertet wird vom Spielleiter.</summary>
    public sealed class KiUrteil
    {
        public string Kennung { get; set; } = string.Empty;

        public KiAntworturteil Urteil { get; set; } = KiAntworturteil.Grenzfall;

        public string Grund { get; set; } = string.Empty;
    }

    /// <summary>Was der Assistent am Spielfeld tun kann - ein geschlossener Wortschatz, ausgeführt wird jeder Schritt vom Programm.</summary>
    public enum KiSpielaktion
    {
        /// <summary>Das Spiel umbenennen.</summary>
        Spielname = 0,

        /// <summary>Eine Spalte überschreiben.</summary>
        Ueberschrift = 1,

        /// <summary>Eine Frage auf eine andere Zelle legen. Was dort lag, rückt nach.</summary>
        Verlegen = 2,

        /// <summary>Eine Frage vom Spielfeld nehmen.</summary>
        Leeren = 3,

        /// <summary>Die Grundpunkte einer Frage setzen.</summary>
        Punkte = 4,

        /// <summary>Die Schwierigkeit einer Frage setzen.</summary>
        Schwierigkeit = 5,

        /// <summary>Eine Frage inhaltlich ändern - wie, arbeitet ein eigener Aufruf aus.</summary>
        FrageAendern = 6,

        /// <summary>Eine neue Frage auf eine Zelle legen - ebenso.</summary>
        NeueFrage = 7,
    }

    /// <summary>Ein Schritt des Assistenten. Alle Zellen meinen den Stand vor allen Schritten.</summary>
    public sealed class KiSpielschritt
    {
        public KiSpielaktion Aktion { get; set; }

        /// <summary>Um welche Zelle es geht, etwa <c>S2Z3</c>.</summary>
        public string? Zelle { get; set; }

        /// <summary>Verlegen: wohin.</summary>
        public string? Ziel { get; set; }

        /// <summary>Überschrift: welche Spalte, ab 1.</summary>
        public int? Spalte { get; set; }

        /// <summary>Punkte oder Stufe.</summary>
        public int? Zahl { get; set; }

        /// <summary>Name, Überschrift oder was an der Frage anders werden soll.</summary>
        public string? Text { get; set; }
    }

    /// <summary>Eine Frage, wie sie die KI zu lesen bekommt.</summary>
    /// <param name="Kennung">Womit die Antwort sie nennt, etwa <c>S2Z3</c>.</param>
    /// <param name="Zusatz">Was der Entwurf nicht ausdrücken kann: Medien, Hinweise neben einer Liste. Nur zur Kenntnis.</param>
    public sealed record KiFragenstand(string Kennung, KiFrageEntwurf Frage, List<string>? Zusatz = null);

    /// <summary>Die Bitte um eine Hilfe. Welche Felder zählen, sagt die <see cref="Art"/>.</summary>
    public sealed class KiHilfeAnfrage
    {
        public KiHilfeArt Art { get; set; }

        /// <summary>Der Wunsch des Spielleiters in eigenen Worten.</summary>
        public string Anweisung { get; set; } = string.Empty;

        /// <summary>Die Fragen, um die es geht.</summary>
        public List<KiFragenstand> Fragen { get; set; } = new();

        /// <summary>Was die KI sonst wissen muss, als Text: vorhandene Themen, Spielstand.</summary>
        public string Stand { get; set; } = string.Empty;

        /// <summary>Die Antworten der Mitspieler, die zu werten sind.</summary>
        public List<KiSpielerantwort> Antworten { get; set; } = new();

        /// <summary>Wie viele Vorschläge gewünscht sind - nur, wo es mehrere gibt.</summary>
        public int Anzahl { get; set; } = 1;

        public const int MaxAnweisung = 4000;
        public const int MaxStand = 40_000;
        public const int MaxFragen = 10;
        public const int MaxAnzahl = 12;
        public const int MaxAntworten = 60;
        public const int MaxAntwortZeichen = 300;
    }

    public enum KiBefundstufe
    {
        /// <summary>Falsch oder so nicht spielbar.</summary>
        Fehler = 0,

        /// <summary>Gibt am Abend vielleicht Streit.</summary>
        Warnung = 1,

        /// <summary>Würde sie besser machen.</summary>
        Tipp = 2,
    }

    /// <summary>Was der KI an einer Frage oder am Spiel auffällt.</summary>
    public sealed class KiBefund
    {
        /// <summary>Welche Frage; <c>null</c>: das ganze Spiel.</summary>
        public string? Kennung { get; set; }

        public KiBefundstufe Stufe { get; set; }

        public string Text { get; set; } = string.Empty;

        /// <summary>Was stattdessen dastehen könnte, <c>null</c> ohne Vorschlag.</summary>
        public string? Vorschlag { get; set; }
    }

    public enum KiFaktenurteil
    {
        Stimmt = 0,
        Unsicher = 1,
        Falsch = 2,
    }

    /// <summary>Wie die KI eine Frage einschätzt - auch die, an der nichts auszusetzen ist.</summary>
    public sealed class KiEinschaetzung
    {
        public string Kennung { get; set; } = string.Empty;

        public KiFaktenurteil Fakten { get; set; } = KiFaktenurteil.Unsicher;

        /// <summary>Wie viele von hundert Gästen sie wohl wissen.</summary>
        public int Wissen { get; set; }

        /// <summary>Vorschlag für die Stufe, 0 bis 10.</summary>
        public int Schwierigkeit { get; set; }
    }

    /// <summary>Ein Thema für eine Spalte.</summary>
    public sealed class KiThema
    {
        /// <summary>Kurz genug für die Überschrift.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Was für Fragen darunter kämen, ein Satz.</summary>
        public string Beschreibung { get; set; } = string.Empty;
    }

    public sealed class KiHilfeAntwort
    {
        /// <summary>Ein Satz oder Text für den Spielleiter.</summary>
        public string Text { get; set; } = string.Empty;

        public KiFrageEntwurf? Entwurf { get; set; }

        public List<KiBefund> Befunde { get; set; } = new();

        public List<KiEinschaetzung> Einschaetzungen { get; set; } = new();

        public List<KiThema> Themen { get; set; } = new();

        public List<KiSpielschritt> Schritte { get; set; } = new();

        public List<KiUrteil> Urteile { get; set; } = new();

        /// <summary>Aufrufe, die heute noch frei sind; <c>null</c> ohne Tageslimit.</summary>
        public int? VerbleibendHeute { get; set; }
    }
}
