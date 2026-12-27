using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Logic.Sicherung;

namespace Quizzer.Views.Sicherung
{
    /// <summary>
    /// Was die Oberfläche vom Sichern braucht (M82). Der SQL Server schreibt die Dateien selbst - ein Test der Fenster setzt
    /// deshalb eine Attrappe, geprüft wird das echte Werk in <c>DatenbanksicherungUnitTests</c>.
    /// </summary>
    internal sealed record Sicherungswerk(
        Func<bool> IstMoeglich,
        Func<IReadOnlyList<Sicherungsdatei>> Vorhandene,
        Func<Sicherungsanlass, Sicherungsdatei> Anlegen,
        Action<Sicherungsdatei> Zurueckholen)
    {
        private static readonly Sicherungswerk Echt = new(
            () => Datenbanksicherung.IstMoeglich,
            Datenbanksicherung.Vorhandene,
            Datenbanksicherung.Anlegen,
            Datenbanksicherung.Zurueckholen);

        internal static Sicherungswerk Aktuell { get; set; } = Echt;

        internal static void Reset() => Aktuell = Echt;

        /// <summary>
        /// Sichert, bevor eine neue Programmfassung die Datenbank umbaut. <c>false</c> heißt: es ging nicht, und der Benutzer will
        /// so nicht weitermachen.
        /// </summary>
        internal static bool SichernVorAktualisierung(bool aktualisierungStehtAn)
        {
            if (!aktualisierungStehtAn || !Aktuell.IstMoeglich())
                return true;

            try
            {
                Aktuell.Anlegen(Sicherungsanlass.VorAktualisierung);
                return true;
            }
            catch (Exception ex)
            {
                Fehlerprotokoll.Schreibe("Sicherung", ex);

                return UserPrompt.Confirm(
                    "Diese Fassung von Quizzer baut die Datenbank um. Die Sicherung davor ließ sich nicht anlegen:"
                    + Environment.NewLine + Environment.NewLine + ex.Message
                    + Environment.NewLine + Environment.NewLine + "Ohne Sicherung weitermachen?",
                    "Sicherung");
            }
        }
    }
}
