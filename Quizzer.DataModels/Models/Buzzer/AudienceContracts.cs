using Quizzer.DataModels.Enumerations;

namespace Quizzer.DataModels.Models.Buzzer
{
    /// <summary>Eine Antwort im Ergebnis des Publikums (E07). Feldnamen = <c>publikum.js</c>.</summary>
    public sealed class AudienceRow
    {
        public string Key { get; set; } = string.Empty;

        public int Votes { get; set; }

        /// <summary>Anteil an allen Stimmen, gerundet.</summary>
        public int Percent { get; set; }
    }

    /// <summary>
    /// Was das Telefon eines Spielers mit Publikumsjoker sieht (E07): wie viele abgestimmt haben, und das Ergebnis erst,
    /// nachdem er es angesehen hat - genau einmal, als Stand dieses Augenblicks. Feldnamen = <c>publikum.js</c>.
    /// </summary>
    public sealed class AudienceClientInfo
    {
        public int Voted { get; set; }

        /// <summary>Die verbundenen Zuschauer samt denen, die abgestimmt haben und gerade getrennt sind.</summary>
        public int Of { get; set; }

        /// <summary>Er darf jetzt nachsehen: noch nicht geschehen, die Runde ist offen, und es gibt Stimmen.</summary>
        public bool CanLook { get; set; }

        /// <summary>Er hat nachgesehen - <see cref="Rows"/> bleibt bis zum Ende der Frage stehen.</summary>
        public bool Looked { get; set; }

        public List<AudienceRow> Rows { get; set; } = new();
    }

    /// <summary>
    /// Was ein Zuschauer sieht (E07). Ein eigener Zustand statt <see cref="ClientLayoutStateDto"/>, damit nichts ans
    /// Telefon eines Zuschauers geht, was einem Spieler gehoert. Feldnamen = <c>zuschauer.js</c>.
    /// </summary>
    public sealed class SpectatorStateDto
    {
        /// <summary>Die Marke der Runde - sie kommt mit der Stimme zurueck, eine fuer eine alte Runde wird verworfen.</summary>
        public int ResetCount { get; set; }

        /// <summary>Taste und Beschriftung; leer, solange es nichts abzustimmen gibt.</summary>
        public Dictionary<string, string> Options { get; set; } = new();

        /// <summary>Ob die Beschriftung am Telefon stehen darf - sonst steht sie nur am Beamer.</summary>
        public bool ShowDesignations { get; set; }

        /// <summary>Ob gerade abgestimmt werden kann.</summary>
        public bool Open { get; set; }

        /// <summary>Die eigene Stimme, wie der Server sie zaehlt.</summary>
        public string? OwnKey { get; set; }

        /// <summary>Wie das Publikum gestimmt hat - erst wenn die Runde zu ist.</summary>
        public List<AudienceRow> Results { get; set; } = new();

        public AnimationScheme AnimationScheme { get; set; }
    }

    /// <summary>Die Stimme eines Zuschauers. Wer stimmt, sagt die Verbindung.</summary>
    public sealed class AudienceBallot
    {
        public string? Key { get; set; }

        public int? ResetCount { get; set; }
    }
}
