using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Beschreibt einen Fragetyp: wie er heisst, was er selbst festlegt, welche Felder der
    /// Spielleiter dafuer ausfuellen muss und welche gar nicht erst gezeigt werden.
    /// <para>
    /// Bis hierher stand dieses Wissen nur verstreut in den Konstruktoren der Unterklassen,
    /// und die Eingabemaske kannte es gar nicht - sie bot jedem Typ dieselben Felder an.
    /// Maske und Pruefung lesen jetzt beide von hier.
    /// </para>
    /// </summary>
    public sealed class QuestionTypeProfile
    {
        /// <summary>Der Fragetyp, den dieses Profil beschreibt.</summary>
        public required QuestionType Typ { get; init; }

        /// <summary>Name des Typs, wie er dem Spielleiter angezeigt wird.</summary>
        public required string DisplayName { get; init; }

        /// <summary>Ein Satz dazu, wofuer dieser Typ gedacht ist.</summary>
        public required string HelpText { get; init; }

        /// <summary>Name der Untertabelle. Wird beim Umwandeln in einen anderen Typ gebraucht.</summary>
        public required string TableName { get; init; }

        // --- Typeigene Werte: setzt der Typ, im Editor nur lesbar ---

        /// <summary>Welche Bedienung die Spieler im Browser bekommen.</summary>
        public required BuzzerControlsLayout BuzzerControlsLayout { get; init; }

        /// <summary>Wie die Schritte auf dem Spielerbildschirm angeordnet werden.</summary>
        public required StepDisplayLayoutMode StepDisplayLayoutMode { get; init; }

        /// <summary>Ob die Antworttasten A, B, C oder 1, 2, 3 heissen.</summary>
        public required QuestionViewKeyType QuestionViewKeyType { get; init; }

        /// <summary>Ob die normalen Schritte bei jedem Spielen neu gemischt werden.</summary>
        public required bool UseRandomSequenceOnNoneFinishSteps { get; init; }

        /// <summary>Ob die Punkte mit jedem aufgedeckten Schritt sinken.</summary>
        public required bool UseProportionalScoreReductionOnStep { get; init; }

        // --- Typbedingte Felder: sichtbar nur bei diesem Typ, aber editierbar ---

        /// <summary>
        /// Ob der Spielleiter einstellen darf, wie viele Antworttasten gewaehlt werden duerfen.
        /// Bewusst editierbar und nicht vom Profil vorgegeben - sonst waere eine
        /// Multiple-Choice-Frage mit mehreren richtigen Antworten wieder unmoeglich.
        /// </summary>
        public bool ShowMaxAllowedKeySelect { get; init; }

        /// <summary>Ob die Antworttexte auf den Tasten im Browser erscheinen sollen.</summary>
        public bool ShowShowTextOnKeySelect { get; init; }

        /// <summary>Ob einzelne Schritte als Loesung markiert werden koennen.</summary>
        public bool ShowIsResultPerStep { get; init; }

        /// <summary>Ob der Typ einen Schaetzwert samt Einheit braucht.</summary>
        public bool ShowExpectedValue { get; init; }

        /// <summary>Ob der Typ ein Bild und die Aufdeck-Einstellungen braucht.</summary>
        public bool ShowRevealImage { get; init; }

        /// <summary>
        /// Ob der Typ einen eigenen Ablauf ohne gewöhnliche Antwortrunde hat (Minispiel, Top 10): dann spielen weder Sonderregeln
        /// noch Joker noch Teamregeln mit - sie setzen eine Runde voraus, in der alle zugleich antworten.
        /// </summary>
        public bool HasOwnFlow { get; init; }

        /// <summary>
        /// Ob der Abschlussbildschirm die Lösung von selbst zeigt - bei der Aufdeckfrage das ganz
        /// aufgedeckte Bild (M41). Dann ist ein eigener Abschlusstext Zugabe, keine Pflicht.
        /// </summary>
        public bool FinishShowsSolution { get; init; }

        /// <summary>
        /// Ob der Beamer ein Medium am Abschluss zeigt. Nur dann bietet die Maske es dort an - die
        /// Aufdeckfrage und die Tafel der Minispiele zeigen auf dem Abschluss keines (M41, F7).
        /// </summary>
        public bool FinishShowsMedium { get; init; }

        /// <summary>
        /// Ob jeder Schritt eine Antworttaste ist, die Telefone und Zuschauer erst zusammen mit dem Beamer bekommen (M62).
        /// </summary>
        public bool RevealsKeysStepwise { get; init; }

        /// <summary>
        /// Ob die Frage auch ohne einen einzigen Schritt gespielt wird: Startbildschirm, Frage,
        /// Abschluss (M41, F4). Sonst gibt es ohne Schritte nichts zu zeigen.
        /// </summary>
        public bool PlayableWithoutSteps { get; init; }

        /// <summary>
        /// Ob zwischen Frage und Abschluss immer ein Bildschirm steht, auch ohne hinterlegten Hinweis: das Bild bei „Wo ist
        /// das?", die Tafel bei „Top 10" und den Minispielen. Ohne ihn käme nach der Frage gleich die Lösung.
        /// </summary>
        public bool NeedsContentStep { get; init; }

        /// <summary>Ob eine falsche Antwort hier etwas kosten kann. Wo nur der Beste gewinnt, liegt niemand „falsch".</summary>
        public bool KnowsMinusPoints { get; init; } = true;

        /// <summary>
        /// Ob die KI solche Fragen entwerfen kann. Ein Minispiel hat keinen Auftrag, „Wo ist das?" braucht ein Ziel im Bild, ein
        /// Lied eine Tondatei - beides kommt von der Spielleitung.
        /// </summary>
        public bool KiCanDraft { get; init; } = true;

        // --- Regeln fuer das Schrittmodell, gelesen von der Pruefung ---

        /// <summary>Wie viele normale Schritte dieser Typ mindestens braucht.</summary>
        public required int MinNormalSteps { get; init; }

        /// <summary>Ob mindestens ein Schritt als Loesung markiert sein muss.</summary>
        public required bool RequiresResultStep { get; init; }

        /// <summary>Ob mehrere Loesungsschritte erlaubt sind.</summary>
        public required bool AllowsMultipleResultSteps { get; init; }

        /// <summary>
        /// Setzt die typeigenen Werte auf die Frage. Wird von den Konstruktoren der
        /// Unterklassen aufgerufen und beim Umwandeln in einen anderen Typ.
        /// </summary>
        public void ApplyTo(QuestionBase question)
        {
            ArgumentNullException.ThrowIfNull(question);

            question.BuzzerControlsLayout = LayoutFor(question);
            question.StepDisplayLayoutMode = StepDisplayLayoutMode;
            question.QuestionViewKeyType = QuestionViewKeyType;
            question.UseRandomSequenceOnNoneFinishSteps = UseRandomSequenceOnNoneFinishSteps;
            question.UseProportionalScoreReductionOnStep = UseProportionalScoreReductionOnStep;
        }

        /// <summary>
        /// Prueft, ob die typeigenen Werte der Frage noch mit dem Profil uebereinstimmen.
        /// Weichen sie ab, wurde die Frage an der Maske vorbei veraendert - im Spiel fuehrt
        /// das etwa zu der Anzeige "Not Supported" auf dem Spielerbildschirm.
        /// </summary>
        public bool MatchesOwnedValues(QuestionBase question)
        {
            ArgumentNullException.ThrowIfNull(question);

            return question.BuzzerControlsLayout == LayoutFor(question)
                && question.StepDisplayLayoutMode == StepDisplayLayoutMode
                && question.QuestionViewKeyType == QuestionViewKeyType
                && question.UseRandomSequenceOnNoneFinishSteps == UseRandomSequenceOnNoneFinishSteps
                && question.UseProportionalScoreReductionOnStep == UseProportionalScoreReductionOnStep;
        }

        /// <summary>
        /// Das Telefon-Layout dieser Frage. Beim Minispiel legt es die Art fest, nicht der Typ (M35 B3):
        /// die Mehrheit laeuft auf der Tastenwahl, die Reaktion auf dem Minispiel-Rahmen.
        /// </summary>
        public BuzzerControlsLayout LayoutFor(QuestionBase question)
            => question is MinigameQuestion minispiel && MinigameProfiles.TryFor(minispiel.Kind, out var art)
                ? art.Layout
                : BuzzerControlsLayout;
    }
}
