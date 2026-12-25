using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Wie lange die Mitspieler für eine Antwort haben (M52): die Vorgabe steht am Spiel, eine Frage kann abweichen.
    /// Leer an der Frage heißt „wie im Spiel", 0 heißt „ohne Countdown".
    /// </summary>
    public static class Antwortzeit
    {
        /// <summary>Längste Antwortzeit in Sekunden, wie die Beratungszeit.</summary>
        public const int MaxSeconds = 600;

        /// <summary>Die Sekunden für diese Frage in diesem Spiel; 0 heißt ohne Countdown. Minispiele haben eine eigene Uhr.</summary>
        public static int Fuer(Game? spiel, QuestionBase? frage)
            => frage is null || QuestionTypeProfiles.For(frage.Typ).HasOwnFlow
                ? 0
                : Math.Clamp(frage.AnswerSeconds ?? spiel?.AnswerSeconds ?? 0, 0, MaxSeconds);

        /// <summary>Die Beanstandung eines Werts, oder <c>null</c> - für Bündel und Abgleich.</summary>
        public static string? Problem(double? sekunden)
            => sekunden is < 0 or > MaxSeconds
                ? $"Die Antwortzeit von {sekunden} s liegt außerhalb von 0 bis {MaxSeconds} s."
                : null;
    }
}
