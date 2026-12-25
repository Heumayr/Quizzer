using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using System.Collections.Concurrent;
using static LocalBuzzer.Service.Base.States.BuzzerInputState;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>
    /// Schaetzfrage-Teil des Spielablaufs: ermittelt aus den Tipps, wer am naechsten dran liegt, und legt den
    /// Vorschlag auf die Karten.
    /// </summary>
    public sealed class Schaetzauswertung : UcViewModelBase
    {
        private readonly Func<QuestionBase?> frage;
        private readonly Func<PlayersResultViewModel?> karten;

        internal Schaetzauswertung(Func<QuestionBase?> frage, Func<PlayersResultViewModel?> karten)
        {
            this.frage = frage;
            this.karten = karten;
        }

        /// <summary>Die aktuelle Frage als Schaetzfrage, sofern es eine ist.</summary>
        public AppreciateQestion? AppreciateQuestion => frage() as AppreciateQestion;

        /// <summary>
        /// Das Ergebnis der Schaetzrunde: alle Tipps mit Abstand, Gewinner markiert.
        /// Liegt erst vor, wenn alle abgegeben haben.
        /// </summary>
        public AppreciateOutcome? AppreciateOutcome { get; private set; }

        /// <summary>
        /// Alle haben abgegeben. Jetzt steht fest, wer am naechsten dran liegt - der Vorschlag
        /// geht an das Ergebnisfenster, wo der Spielleiter ihn uebernehmen oder aendern kann.
        /// </summary>
        internal void Werte(ConcurrentDictionary<Guid, InputResult> inputs)
        {
            AppreciateOutcome = EvaluateGuesses(inputs);

            karten()?.ApplyAppreciateOutcome(AppreciateOutcome, inputs);

            OnPropertyChanged(nameof(AppreciateOutcome));
            OnPropertyChanged(nameof(AppreciateSummary));
        }

        /// <summary>
        /// Wertet die Tipps aus. Wertet der Typ keine Eingaben, gibt es nichts zu rechnen - dann bleibt es
        /// bei einer leeren Auswertung, statt irgendetwas zu erfinden.
        /// </summary>
        internal AppreciateOutcome? EvaluateGuesses(ConcurrentDictionary<Guid, InputResult> inputs)
        {
            var guesses = inputs.ToDictionary(pair => pair.Key, pair => (string?)pair.Value.Value);
            var seitenverhaeltnis = frage() is LocationQuestion ort ? Ortsbild.BreiteZuHoehe(ort) : 1;

            return Eingabewertung.Werte(frage(), guesses, seitenverhaeltnis);
        }

        /// <summary>„Wo ist das?" (M54): jeder gesetzte Punkt mit Namen - fuer den Beamer am Ende.</summary>
        public IReadOnlyList<Ortstipp> Ortstipps
            => frage() is not LocationQuestion || AppreciateOutcome == null ? []
            : [.. from tipp in AppreciateOutcome.Guesses
                  let punkt = Bildpunkt.Lies(tipp.RawInput)
                  where punkt != null
                  select new Ortstipp(karten()?.DisplayNameOf(tipp.PlayerId) ?? "?", punkt.Value, tipp.IsWinner)];

        /// <summary>Kurzfassung fuer den Spielleiter: Sollwert und wer ihn am besten getroffen hat.</summary>
        public string AppreciateSummary
        {
            get
            {
                if (Eingabewertung.Aufforderung(frage()).Length == 0)
                    return string.Empty;

                // „Wo ist das?" hat keine Lösung in Worten - das Ziel steht im Bild.
                var loesung = Eingabewertung.Loesung(frage());
                var kopf = loesung.Length > 0 ? $"Richtig wäre: {loesung}" : string.Empty;

                if (AppreciateOutcome is not { HasWinner: true })
                    return kopf;

                var winners = AppreciateOutcome.Guesses
                    .Where(g => g.IsWinner)
                    .Select(g => karten()?.DisplayNameOf(g.PlayerId) ?? "?")
                    .Order()
                    .ToList();

                var satz = frage() is FreeTextQuestion ? $"Passt: {string.Join(", ", winners)}."
                    : winners.Count == 1 ? $"Am nächsten dran: {winners[0]}."
                    : $"Gleichauf: {string.Join(", ", winners)}.";

                return kopf.Length > 0 ? $"{kopf}. {satz}" : satz;
            }
        }

        /// <summary>Setzt die Auswertung zurueck, wenn die Frage geschlossen wird.</summary>
        internal void Leere()
        {
            AppreciateOutcome = null;
            OnPropertyChanged(nameof(AppreciateOutcome));
            OnPropertyChanged(nameof(AppreciateSummary));
        }
    }
}
