using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.Views.GameViews.Spielerkarte
{
    /// <summary>
    /// Bestenliste an der Spielerkarte (M35 C9): Messwert der Runde und Klaus gehen beim Speichern ans Ergebnis.
    /// <para>
    /// <b>Der Rohwert ist Messung, kein Vorschlag</b> (E1 betrifft Punkte): eine andere Bewertung von Hand laesst ihn
    /// stehen. <b>Ein Klau zaehlt, wenn sein Vorschlag beim Speichern noch mit seinem Grund auf der Karte steht</b>;
    /// waehlt der Spielleiter eine andere Bewertung, ist er verworfen.
    /// </para>
    /// </summary>
    internal sealed class Bestwertmeldung
    {
        /// <summary>Ob die Runde schon Messwerte gemeldet hat - vorher schreibt das Speichern keinen Rohwert.</summary>
        private bool gemeldet;

        /// <summary>Der zuletzt gemeldete Messwert; <c>null</c>: keiner (nichts abgegeben, ungueltig, Runde verworfen).</summary>
        internal int? Messwert { get; private set; }

        /// <summary>Uebernimmt den Messwert der Runde - eine Wiederholung meldet neu und ersetzt ihn.</summary>
        internal void Uebernimm(int? wert)
        {
            gemeldet = true;
            Messwert = wert;
        }

        /// <summary>Schreibt den Rohwert ans Ergebnis, wenn er sich geaendert hat.</summary>
        internal void SchreibeMesswert(QuestionResult ergebnis, QuestionBase? frage, DateTimeOffset jetzt)
        {
            if (!gemeldet || !FuehrtBestwert(frage) || ergebnis.RecordValue == Messwert)
                return;

            ergebnis.RecordValue = Messwert;
            ergebnis.RecordedAt = Messwert == null ? null : jetzt;
        }

        /// <summary>Die Klaus des Vorschlags, dessen Grund noch auf der Karte steht - Minispiel oder Sonderregel.</summary>
        internal static int Klaus(string? grund, params IEnumerable<Punktevorschlag?> vorschlaege)
            => grund == null ? 0 : vorschlaege.FirstOrDefault(v => v is { Klaus: > 0 } && v.Grund == grund)?.Klaus ?? 0;

        /// <summary>Nur Arten mit Bestwert - der Server weist einen Rohwert an jeder anderen Frage ab.</summary>
        private static bool FuehrtBestwert(QuestionBase? frage)
            => frage is MinigameQuestion minispiel
               && MinigameProfiles.TryFor(minispiel.Kind, out var profil)
               && profil.Record != null;
    }
}
