using Quizzer.DataModels.Enumerations;

namespace Quizzer.DataModels.Transfer.Ki
{
    /// <summary>Wohin die Entwürfe einer Anfrage im Spielfeld gehören (M80): eine Spalte, je Entwurf eine Reihe.</summary>
    public sealed class KiSpielfeld
    {
        /// <summary>So viele wie <see cref="KiEntwurfAnfrage.Anzahl"/>.</summary>
        public List<KiReihe> Reihen { get; set; } = new();

        /// <summary>Woraus die KI wählen darf; leer: aus allen, die sie entwerfen kann.</summary>
        public List<QuestionType> Typen { get; set; } = new();

        /// <summary>Die übrigen Spalten - was dorthin gehört, soll hier nicht vorkommen.</summary>
        public List<string> AndereThemen { get; set; } = new();

        /// <summary>Fragen, die es schon gibt.</summary>
        public List<string> Vorhanden { get; set; } = new();

        public const int MaxAndereThemen = 30;
        public const int MaxVorhanden = 80;
        public const int MaxZeichen = 200;
    }

    /// <summary>Was eine Reihe verlangt.</summary>
    public sealed class KiReihe
    {
        /// <summary>Ab 1, von oben.</summary>
        public int Nummer { get; set; }

        public int Punkte { get; set; }

        /// <summary>0 bis 10, wie <see cref="Difficulty"/>.</summary>
        public int Schwierigkeit { get; set; }

        /// <summary>Ein Vorschlag, damit sich die Fragetypen abwechseln.</summary>
        public QuestionType? Typ { get; set; }
    }
}
