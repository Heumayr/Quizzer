using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Die Fragetyp-Profile. Einzige Stelle, an der steht, was ein Typ mitbringt.
    /// </summary>
    public static class QuestionTypeProfiles
    {
        private static readonly QuestionTypeProfile Default = new()
        {
            Typ = QuestionType.Default,
            DisplayName = "Standardfrage",
            HelpText = "Der Spielleiter liest die Frage vor, der erste Buzzer darf antworten. "
                     + "Hinweise werden in fester Reihenfolge aufgedeckt.",
            TableName = nameof(DefaultQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.Buzzer,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Vertical,
            QuestionViewKeyType = QuestionViewKeyType.Alphabetical,
            UseRandomSequenceOnNoneFinishSteps = false,
            UseProportionalScoreReductionOnStep = false,
            ShowIsResultPerStep = true,
            FinishShowsMedium = true,
            PlayableWithoutSteps = true,
            MinNormalSteps = 0,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = true,
        };

        private static readonly QuestionTypeProfile MultipleChoice = new()
        {
            Typ = QuestionType.MultipleChoice,
            DisplayName = "Multiple Choice",
            HelpText = "Die Spieler wählen am Telefon eine Antworttaste. Die Optionen werden "
                     + "gemischt und im Raster angezeigt. Mindestens eine Option muss als "
                     + "Lösung markiert sein.",
            TableName = nameof(MultipleChoiceQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.KeySelect,
            RevealsKeysStepwise = true,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Grid,
            QuestionViewKeyType = QuestionViewKeyType.Alphabetical,
            UseRandomSequenceOnNoneFinishSteps = true,
            UseProportionalScoreReductionOnStep = false,
            ShowMaxAllowedKeySelect = true,
            ShowShowTextOnKeySelect = true,
            ShowIsResultPerStep = true,
            FinishShowsMedium = true,
            MinNormalSteps = 2,
            RequiresResultStep = true,
            AllowsMultipleResultSteps = true,
        };

        private static readonly QuestionTypeProfile Properties = new()
        {
            Typ = QuestionType.Properties,
            DisplayName = "Eigenschaftsfrage",
            HelpText = "Hinweise werden nacheinander aufgedeckt; mit jedem Hinweis sinken die "
                     + "erreichbaren Punkte. Die Spieler buzzern und antworten mündlich.",
            TableName = nameof(PropertiesQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.Buzzer,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Vertical,
            QuestionViewKeyType = QuestionViewKeyType.Numerical,
            UseRandomSequenceOnNoneFinishSteps = false,
            UseProportionalScoreReductionOnStep = true,
            ShowIsResultPerStep = true,
            FinishShowsMedium = true,
            MinNormalSteps = 1,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = true,
        };

        private static readonly QuestionTypeProfile Appreciate = new()
        {
            Typ = QuestionType.Appreciate,
            DisplayName = "Schätzfrage",
            HelpText = "Die Spieler tippen einen Wert ein. Wer am nächsten dran liegt, gewinnt - "
                     + "das ermittelt das Spiel selbst aus Sollwert und Einheit.",
            TableName = nameof(AppreciateQestion),
            BuzzerControlsLayout = BuzzerControlsLayout.Input,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Vertical,
            QuestionViewKeyType = QuestionViewKeyType.Numerical,
            UseRandomSequenceOnNoneFinishSteps = false,
            UseProportionalScoreReductionOnStep = false,
            ShowExpectedValue = true,
            FinishShowsMedium = true,
            PlayableWithoutSteps = true,
            MinNormalSteps = 0,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = false,
        };

        private static readonly QuestionTypeProfile Reveal = new()
        {
            Typ = QuestionType.Reveal,
            DisplayName = "Aufdeckfrage",
            HelpText = "Ein Bild wird schrittweise sichtbar - entweder fallen nacheinander "
                     + "verdeckende Flächen weg, oder das Bild wird von Schritt zu Schritt "
                     + "schärfer. Wer zuerst buzzert, darf raten.",
            TableName = nameof(RevealQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.Buzzer,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Vertical,
            QuestionViewKeyType = QuestionViewKeyType.Numerical,
            UseRandomSequenceOnNoneFinishSteps = false,

            // Wer frueh raet, sieht weniger - der Punkteabzug je Schritt ist hier der Sinn der
            // Sache und keine Einstellung.
            UseProportionalScoreReductionOnStep = true,

            ShowRevealImage = true,
            // Auf dem Abschluss ist das Bild frei (RevealStepView) und die Punkte stehen auf 0
            // (PlayerResultContext) - auch ohne eingetragenen Text.
            FinishShowsSolution = true,
            MinNormalSteps = 1,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = false,
        };

        private static readonly QuestionTypeProfile Ordering = new()
        {
            Typ = QuestionType.Ordering,
            DisplayName = "Reihenfolge",
            HelpText = "Die Spieler tippen die Elemente am Telefon in der richtigen Reihenfolge an. "
                     + "Die Elemente werden gemischt angezeigt; jedes Element am richtigen Platz "
                     + "bringt seinen Anteil der Punkte.",
            TableName = nameof(OrderingQuestion),

            // Dieselbe Tastenwahl wie Multiple Choice - nur zaehlt hier die Reihenfolge der
            // Klicks, und gewaehlt werden muessen alle (BuzzerKeySelectorInfo.Ordered).
            BuzzerControlsLayout = BuzzerControlsLayout.KeySelect,
            RevealsKeysStepwise = true,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Grid,
            QuestionViewKeyType = QuestionViewKeyType.Alphabetical,
            UseRandomSequenceOnNoneFinishSteps = true,
            UseProportionalScoreReductionOnStep = false,
            ShowShowTextOnKeySelect = true,
            ShowIsResultPerStep = false,
            FinishShowsMedium = true,
            KnowsMinusPoints = false,
            MinNormalSteps = 3,
            RequiresResultStep = false,

            // Haekchen bedeuten hier nichts. Erlaubt bleiben sie trotzdem, damit eine
            // umgewandelte Multiple-Choice-Frage sie beim Zurueckwandeln noch hat.
            AllowsMultipleResultSteps = true,
        };

        private static readonly QuestionTypeProfile Matching = new()
        {
            Typ = QuestionType.Matching,
            DisplayName = "Zuordnung",
            HelpText = "Links stehen feste Begriffe, rechts gemischt ihre Gegenstücke. Die Spieler "
                     + "tippen am Telefon zu jedem Begriff der Reihe nach das passende Gegenstück "
                     + "an; jedes richtige Paar bringt seinen Anteil der Punkte.",
            TableName = nameof(MatchingQuestion),

            // Dieselbe Mechanik wie die Reihenfolge: Platz i der Abgabe ist das Gegenstueck zu
            // Begriff i. Wertung und Telefon teilen sich deshalb den Weg (ReihenfolgeEvaluator).
            BuzzerControlsLayout = BuzzerControlsLayout.KeySelect,
            RevealsKeysStepwise = true,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Grid,
            QuestionViewKeyType = QuestionViewKeyType.Alphabetical,
            UseRandomSequenceOnNoneFinishSteps = true,
            UseProportionalScoreReductionOnStep = false,
            ShowShowTextOnKeySelect = true,
            ShowIsResultPerStep = false,
            FinishShowsMedium = true,
            MinNormalSteps = 3,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = true,
        };

        private static readonly QuestionTypeProfile TrueFalse = new()
        {
            Typ = QuestionType.TrueFalse,
            DisplayName = "Wahr oder falsch",
            HelpText = "Mehrere Aussagen; alle Spieler beurteilen am Telefon jede als wahr oder "
                     + "falsch. Der Haken markiert die wahren Aussagen. Jede richtig beurteilte "
                     + "Aussage bringt ihren Anteil der Punkte.",
            TableName = nameof(TrueFalseQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.KeySelect,
            RevealsKeysStepwise = true,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Grid,
            QuestionViewKeyType = QuestionViewKeyType.Alphabetical,
            UseRandomSequenceOnNoneFinishSteps = true,
            UseProportionalScoreReductionOnStep = false,
            ShowShowTextOnKeySelect = true,
            ShowIsResultPerStep = true,
            FinishShowsMedium = true,
            MinNormalSteps = 2,

            // Alle Aussagen duerfen falsch sein - auch das ist eine Runde.
            RequiresResultStep = false,
            AllowsMultipleResultSteps = true,
        };

        private static readonly QuestionTypeProfile Minigame = new()
        {
            HasOwnFlow = true,
            Typ = QuestionType.Minigame,
            DisplayName = "Minispiel",
            HelpText = "Statt einer Frage ein kleines Spiel für alle am Telefon. Die Art wählen Sie "
                     + "in der Maske; was gewählt werden kann, steht in den Zeilen. Die Punkte "
                     + "sind Vorschläge - gebucht wird erst, wenn Sie bestätigen.",
            TableName = nameof(MinigameQuestion),

            // Rueckfall fuer eine unbekannte Art; sonst traegt die Art das Layout (LayoutFor, M35 B3).
            BuzzerControlsLayout = BuzzerControlsLayout.KeySelect,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Grid,
            QuestionViewKeyType = QuestionViewKeyType.Alphabetical,
            UseRandomSequenceOnNoneFinishSteps = false,
            UseProportionalScoreReductionOnStep = false,
            ShowShowTextOnKeySelect = true,
            ShowIsResultPerStep = false,

            KnowsMinusPoints = false,
            KiCanDraft = false,
            // Was die Art braucht, prueft MinigameChecks je Art - eine Reaktion hat gar keine Zeilen. Name, Frage und Tafel
            // zeigt der Beamer trotzdem (M63).
            NeedsContentStep = true,
            PlayableWithoutSteps = true,
            MinNormalSteps = 0,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = true,
        };

        private static readonly QuestionTypeProfile Location = new()
        {
            Typ = QuestionType.Location,
            DisplayName = "Wo ist das?",
            HelpText = "Alle sehen am Telefon dasselbe Bild - eine Landkarte, ein Foto, einen Plan - und tippen "
                     + "auf die gesuchte Stelle. Wer am nächsten dran liegt, gewinnt; am Ende zeigt der "
                     + "Beamer alle Punkte und das Ziel.",
            TableName = nameof(LocationQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.Input,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Vertical,
            QuestionViewKeyType = QuestionViewKeyType.Numerical,
            UseRandomSequenceOnNoneFinishSteps = false,
            UseProportionalScoreReductionOnStep = false,
            FinishShowsSolution = true,
            NeedsContentStep = true,
            PlayableWithoutSteps = true,
            KnowsMinusPoints = false,
            KiCanDraft = false,
            MinNormalSteps = 0,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = false,
        };

        private static readonly QuestionTypeProfile Song = new()
        {
            Typ = QuestionType.Song,
            DisplayName = "Lied erkennen",
            HelpText = "Erst eine Sekunde Musik, dann drei, dann zehn: jede Stufe spielt mehr vom selben Lied, und mit "
                     + "jeder sinken die Punkte. Wer zuerst buzzert, darf raten.",
            TableName = nameof(SongQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.Buzzer,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Vertical,
            QuestionViewKeyType = QuestionViewKeyType.Numerical,
            UseRandomSequenceOnNoneFinishSteps = false,

            // Wer frueh erkennt, bekommt mehr - das ist der Sinn der Sache und keine Einstellung.
            UseProportionalScoreReductionOnStep = true,
            FinishShowsMedium = true,
            KiCanDraft = false,
            MinNormalSteps = 1,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = false,
        };

        private static readonly QuestionTypeProfile TopList = new()
        {
            Typ = QuestionType.TopList,
            DisplayName = "Top 10",
            HelpText = "Reihum nennt jeder einen Begriff der Liste. Steht er darauf, wird er am Beamer aufgedeckt; wer "
                     + "danebenliegt, scheidet aus. Es gewinnt, wer als Letzter übrig bleibt.",
            TableName = nameof(TopListQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.Input,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Vertical,
            QuestionViewKeyType = QuestionViewKeyType.Numerical,
            UseRandomSequenceOnNoneFinishSteps = false,
            UseProportionalScoreReductionOnStep = false,
            HasOwnFlow = true,
            FinishShowsSolution = true,
            NeedsContentStep = true,
            PlayableWithoutSteps = true,
            KnowsMinusPoints = false,
            MinNormalSteps = 0,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = false,
        };

        private static readonly QuestionTypeProfile FreeText = new()
        {
            Typ = QuestionType.FreeText,
            DisplayName = "Freitext für alle",
            HelpText = "Alle tippen ihre Antwort am Telefon. Das Spiel vergleicht mit den hinterlegten Antworten, verzeiht "
                     + "kleine Tippfehler und schlägt vor, wer richtig liegt - Sie bestätigen.",
            TableName = nameof(FreeTextQuestion),
            BuzzerControlsLayout = BuzzerControlsLayout.Input,
            StepDisplayLayoutMode = StepDisplayLayoutMode.Vertical,
            QuestionViewKeyType = QuestionViewKeyType.Numerical,
            UseRandomSequenceOnNoneFinishSteps = false,
            UseProportionalScoreReductionOnStep = false,
            FinishShowsSolution = true,
            FinishShowsMedium = true,
            PlayableWithoutSteps = true,
            MinNormalSteps = 0,
            RequiresResultStep = false,
            AllowsMultipleResultSteps = false,
        };

        /// <summary>Alle Profile in der Reihenfolge, in der sie angeboten werden.</summary>
        public static IReadOnlyList<QuestionTypeProfile> All { get; } =
            [Default, MultipleChoice, Properties, Appreciate, Reveal, Ordering, Matching, TrueFalse, Minigame,
             Location, Song, TopList, FreeText];

        /// <summary>Liefert das Profil zu einem Fragetyp.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Bei einem unbekannten Typ.</exception>
        public static QuestionTypeProfile For(QuestionType typ)
            => All.FirstOrDefault(p => p.Typ == typ)
               ?? throw new ArgumentOutOfRangeException(nameof(typ), typ, "Unbekannter Fragetyp.");
    }
}
