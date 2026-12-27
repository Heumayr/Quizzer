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

        /// <summary>Wie viele Vorschläge gewünscht sind - nur, wo es mehrere gibt.</summary>
        public int Anzahl { get; set; } = 1;

        public const int MaxAnweisung = 4000;
        public const int MaxStand = 40_000;
        public const int MaxFragen = 10;
        public const int MaxAnzahl = 12;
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

        /// <summary>Aufrufe, die heute noch frei sind; <c>null</c> ohne Tageslimit.</summary>
        public int? VerbleibendHeute { get; set; }
    }
}
