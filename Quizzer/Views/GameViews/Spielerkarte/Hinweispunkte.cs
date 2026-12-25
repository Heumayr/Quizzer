using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;

namespace Quizzer.Views.GameViews.Spielerkarte
{
    /// <summary>
    /// Was „richtig" in diesem Moment bringt - bei Hinweisfragen sinkt es mit jedem Schritt. Karten, Fragefenster und
    /// Teamwertung fragen hier; die Rechnung selbst steht in <see cref="Punkteabzug"/>, die auch der Frageneditor nutzt.
    /// </summary>
    internal static class Hinweispunkte
    {
        internal static int PunkteJetzt(GameGridCoordinate? coordinate, CurrentQuestionViewModel? question)
        {
            var punkte = coordinate?.CurrentPoints ?? 0;

            if (coordinate?.QuestionBase is not { UseProportionalScoreReductionOnStep: true } frage)
                return punkte;

            // F16: auf dem Aufloesungsschritt kann niemand mehr raten - er gibt nichts mehr.
            if (question?.CurrentStep?.IsFinish == true)
                return 0;

            return Punkteabzug.Verbleibend(
                punkte, HinweiseVon(coordinate), GezeigteHinweise(question), frage.ScoreReductionMode, frage.ScoreReductionFactor);
        }

        /// <summary>
        /// Wie viele Hinweise die Frage hat. Start-, Abschluss- und ergaenzter Fragebildschirm tragen keinen - zaehlten sie mit,
        /// verschoebe sich der Abzug.
        /// </summary>
        internal static int HinweiseVon(GameGridCoordinate? coordinate)
            => coordinate?.QuestionBase?.OrderedSteps.Count(s => !s.IsStart && !s.IsFinish && !s.IsQuestionOnly) ?? 0;

        /// <summary>
        /// Wie viele Hinweise der Spieler <b>sieht</b>, waehrend er antwortet: der gerade gezeigte zaehlt mit,
        /// <c>PreviousStepsCount</c> kennt nur die davor.
        /// </summary>
        internal static int GezeigteHinweise(CurrentQuestionViewModel? question)
        {
            var vorher = question?.CurrentStepContext?.PreviousStepsCount ?? 0;

            return question?.CurrentStep is { IsStart: false, IsFinish: false, IsQuestionOnly: false } ? vorher + 1 : vorher;
        }
    }
}
