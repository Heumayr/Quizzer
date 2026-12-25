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
        /// Wertet die Tipps aus. Ohne Schaetzfrage gibt es nichts zu rechnen - dann bleibt es
        /// bei einer leeren Auswertung, statt irgendetwas zu erfinden.
        /// </summary>
        internal AppreciateOutcome? EvaluateGuesses(ConcurrentDictionary<Guid, InputResult> inputs)
        {
            if (AppreciateQuestion == null)
                return null;

            var guesses = inputs.ToDictionary(pair => pair.Key, pair => (string?)pair.Value.Value);

            return AppreciateEvaluator.Evaluate(AppreciateQuestion, guesses);
        }

        /// <summary>Kurzfassung fuer den Spielleiter: Sollwert und wer ihn am besten getroffen hat.</summary>
        public string AppreciateSummary
        {
            get
            {
                if (AppreciateQuestion == null)
                    return string.Empty;

                var expected = AppreciateEvaluator.DescribeExpected(AppreciateQuestion);

                if (AppreciateOutcome is not { HasWinner: true })
                    return $"Richtig wäre: {expected}";

                var winners = AppreciateOutcome.Guesses
                    .Where(g => g.IsWinner)
                    .Select(g => karten()?.DisplayNameOf(g.PlayerId) ?? "?")
                    .ToList();

                return winners.Count == 1
                    ? $"Richtig wäre: {expected}. Am nächsten dran: {winners[0]}."
                    : $"Richtig wäre: {expected}. Gleichauf: {string.Join(", ", winners)}.";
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
