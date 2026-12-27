using Quizzer.DataModels.Enumerations;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>Ein fertiger Wunsch an die KI (M81): was auf dem Knopf steht und was sie zu lesen bekommt.</summary>
    public sealed record KiWunsch(string Name, string Anweisung)
    {
        private static readonly KiWunsch[] Immer =
        [
            new("Leichter", "Mach die Frage deutlich leichter, beim selben Thema."),
            new("Schwerer", "Mach die Frage deutlich schwerer, beim selben Thema."),
            new("Kürzer und klarer", "Formuliere den Fragetext kürzer und so, dass man ihn beim Vorlesen sofort versteht."),
            new("Witziger", "Formuliere den Fragetext mit Augenzwinkern. Fakten und Lösung bleiben."),
            new("Rechtschreibung", "Berichtige nur Rechtschreibung, Grammatik und Zeichensetzung, sonst nichts."),
        ];

        /// <summary>Was bei diesem Fragetyp sinnvoll ist - die eigenen Wünsche des Typs zuerst.</summary>
        public static IReadOnlyList<KiWunsch> Fuer(QuestionType typ) =>
        [
            .. typ switch
            {
                QuestionType.Default or QuestionType.Properties =>
                [
                    new("Mehr Hinweise", "Ergänze zwei weitere Hinweise und ordne alle vom schweren zum leichten. Die vorhandenen bleiben im Wortlaut."),
                    new("Hinweise ordnen", "Ordne die Hinweise vom schweren zum leichten. Verrät ein früher Hinweis zu viel, schreibe ihn um."),
                ],
                QuestionType.MultipleChoice =>
                [
                    new("Kniffligere Antworten", "Ersetze die falschen Antworten durch plausiblere, die man leicht verwechselt. Falsch müssen sie eindeutig bleiben."),
                    new("Mehr Antworten", "Ergänze zwei weitere falsche, aber plausible Antworten."),
                ],
                QuestionType.TrueFalse => [new("Mehr Aussagen", "Ergänze zwei weitere Aussagen, davon eine wahre und eine falsche.")],
                QuestionType.Ordering => [new("Mehr Elemente", "Ergänze ein bis zwei weitere Elemente an der richtigen Stelle.")],
                QuestionType.Matching => [new("Mehr Paare", "Ergänze zwei weitere Paare, die eindeutig zuzuordnen sind.")],
                QuestionType.FreeText or QuestionType.TopList =>
                    [new("Weitere Schreibweisen", "Ergänze je Zeile übliche andere Schreibweisen, Abkürzungen und Kurzformen derselben Antwort, mit | getrennt.")],
                _ => (KiWunsch[])[],
            },
            .. Immer,
        ];
    }
}
