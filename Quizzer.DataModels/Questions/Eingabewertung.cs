using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Was die Fragen mit getippter Abgabe unterscheidet - Schätzfrage, „Wo ist das?", „Freitext für alle" (M54): wer den
    /// Vorschlag „richtig" bekommt, was auf der Karte steht und was die Lösung ist. Fenster und Karten fragen nur hier.
    /// </summary>
    public static class Eingabewertung
    {
        /// <param name="frage">Die gespielte Frage.</param>
        /// <param name="tipps">Je Spieler, was vom Telefon kam.</param>
        /// <param name="breiteZuHoehe">Das Seitenverhältnis des Bildes bei „Wo ist das?".</param>
        /// <returns>Alle Tipps, die Gewinner markiert; <c>null</c>, wenn dieser Typ keine Eingaben wertet.</returns>
        public static AppreciateOutcome? Werte(QuestionBase? frage, IReadOnlyDictionary<Guid, string?> tipps, double breiteZuHoehe = 1)
            => frage switch
            {
                AppreciateQestion schaetzung => AppreciateEvaluator.Evaluate(schaetzung, tipps),
                LocationQuestion ort => AppreciateEvaluator.Rank(
                    tipps.Select(t => (t.Key, t.Value ?? string.Empty, AbstandZumZiel(ort, t.Value, breiteZuHoehe))), 0),
                FreeTextQuestion freitext => WerteFreitext(freitext, tipps),
                _ => null,
            };

        private static double? AbstandZumZiel(LocationQuestion ort, string? tipp, double breiteZuHoehe)
            => ort.Ziel is { } ziel && Bildpunkt.Lies(tipp) is { } punkt ? punkt.AbstandZu(ziel, breiteZuHoehe) : null;

        private static AppreciateOutcome WerteFreitext(FreeTextQuestion frage, IReadOnlyDictionary<Guid, string?> tipps)
        {
            var antworten = Begriffsliste.Lies(frage.AcceptedAnswers);
            var gewertet = tipps
                .Select(t => new AppreciateGuess(t.Key, t.Value ?? string.Empty, null, null, IstRichtig(antworten, t.Value)))
                .ToList();

            return new AppreciateOutcome(gewertet, gewertet.Where(g => g.IsWinner).Select(g => g.PlayerId).ToList());
        }

        private static bool IstRichtig(IReadOnlyList<Begriff> antworten, string? tipp)
            => antworten.Any(a => a.Alle.Any(soll => Antwortvergleich.Passt(tipp, soll)));

        /// <summary>Der Satz unter dem Tipp auf der Spielerkarte.</summary>
        public static string Urteilssatz(QuestionBase? frage, AppreciateGuess? tipp)
            => (frage, tipp) switch
            {
                (_, null) => string.Empty,
                (AppreciateQestion schaetzung, _) => AppreciateEvaluator.DescribeDistance(schaetzung, tipp),
                (LocationQuestion, { Distance: { } abstand }) => Ortsabstand(abstand),
                (LocationQuestion { Ziel: null }, _) => "kein Ziel hinterlegt",
                (FreeTextQuestion, { IsWinner: true }) => "passt zur Lösung",
                (FreeTextQuestion, _) => "passt nicht – bitte prüfen",
                _ => tipp.IsValid ? string.Empty : "nicht lesbar",
            };

        private static string Ortsabstand(double anteil)
            => anteil < 0.01 ? "genau getroffen" : $"{anteil * 100:0.#} % der Bildbreite daneben";

        /// <summary>Wie eine Abgabe zu lesen ist - der Tipp ins Bild kommt als zwei Zahlen, die niemandem etwas sagen.</summary>
        public static string Anzeige(QuestionBase? frage, string? wert)
            => frage is LocationQuestion && Bildpunkt.Lies(wert) != null ? "Punkt gesetzt" : wert ?? string.Empty;

        /// <summary>Die Lösung in Worten; leer, wo es keine gibt oder sie nur im Bild steht.</summary>
        public static string Loesung(QuestionBase? frage)
            => frage switch
            {
                AppreciateQestion schaetzung => AppreciateEvaluator.DescribeExpected(schaetzung),
                FreeTextQuestion freitext => Begriffsliste.Lies(freitext.AcceptedAnswers).FirstOrDefault()?.Name ?? string.Empty,
                _ => string.Empty,
            };

        /// <summary>Was die Spieler am Telefon tun sollen - die Zeile am Beamer; leer bei allen anderen Typen.</summary>
        public static string Aufforderung(QuestionBase? frage)
            => frage switch
            {
                AppreciateQestion s => $"Schätzt am Telefon: {AppreciateEvaluator.PlaceholderFor(s.ValueKind, s.Unit)}",
                FreeTextQuestion => "Tippt eure Antwort am Telefon",
                LocationQuestion => "Tippt am Telefon auf die richtige Stelle",
                _ => string.Empty,
            };
    }
}
