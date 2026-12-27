using LocalBuzzer.Service.Hubs.Accessors;
using Quizzer.DataModels.Enumerations;

namespace LocalBuzzer.Service.Base.States
{
    /// <summary>Auf wie viele Abgaben eine Antwortrunde wartet (Tastenwahl und Eingabe).</summary>
    internal static class Rundenteilnehmer
    {
        /// <summary>
        /// Wer antworten darf (M35 C3b) und ein Telefon hat. Ein getrenntes haelt die Runde weiter offen, denn meist ist nur der
        /// Bildschirm ausgegangen. Wer nie eins angemeldet hat, spielt ohne: auf ihn wartete sonst jede Runde vergeblich (M82).
        /// </summary>
        public static int Erwartet(GameAccessor spiel, AnswerLock sperre, Func<Guid, bool> hatAbgegeben)
            => spiel.GetGame?.Invoke()?.Players?.Count(p => sperre.Allows(p.Id)
                && (p.ConnectionState != PlayerConnection.Unknown || hatAbgegeben(p.Id))) ?? 0;
    }
}
