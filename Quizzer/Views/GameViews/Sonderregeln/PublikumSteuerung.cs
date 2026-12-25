using LocalBuzzer.Service.Base.Publikum;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.Views.BuzzerViews;

namespace Quizzer.Views.GameViews.Sonderregeln
{
    /// <summary>
    /// Das Publikum im Fragefenster (E07): bei Multiple Choice stimmen die Zuschauer immer mit ab, und wer den
    /// Publikumsjoker eingeloest hat, darf das Ergebnis einmal ansehen. Gezaehlt wird am Server
    /// (<see cref="AudiencePoll"/>); hier steht nur, welche Frage gemeint ist und wer nachsehen darf.
    /// </summary>
    internal sealed class PublikumSteuerung(Func<BuzzerControlsViewModel?> buzzer)
    {
        private AudiencePoll? Abstimmung => buzzer()?.BuzzerController?.StateManager?.Audience;

        private static bool KannAbstimmen(QuestionBase? frage) => frage is { Typ: QuestionType.MultipleChoice };

        /// <summary>Ob der Publikumsjoker bei dieser Frage etwas bringt: Antworten zur Wahl, und jemand schaut zu.</summary>
        public bool KannGefragtWerden(QuestionBase? frage) => KannAbstimmen(frage) && Abstimmung?.Spectators.Count > 0;

        /// <summary>Vor dem Ausspielen: ab jetzt stimmen die Zuschauer ueber diese Frage ab.</summary>
        public void Oeffne(QuestionBase? frage)
        {
            if (frage != null && KannAbstimmen(frage))
                Abstimmung?.Open(frage.Id);
        }

        public void LasseAnsehen(IReadOnlyCollection<Guid> spieler) => Abstimmung?.SetAskers(spieler);

        /// <summary>Die Frage wird verlassen - ohne zu senden, das tut das Zuruecksetzen danach.</summary>
        public void Schliesse() => Abstimmung?.Close();
    }
}
