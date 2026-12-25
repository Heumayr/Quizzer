using Quizzer.DataModels;
using Quizzer.Server;

namespace Quizzer.Views.Fragenkatalog
{
    /// <summary>
    /// Für welches Konto Sammelwege sich beschränken müssen: im Servermodus ohne Adminrecht weist der Server Änderungen an
    /// fremden Fragen und das Löschen von Kategorien ab. Dann lässt das Programm sie gleich weg.
    /// </summary>
    internal static class Schreibrecht
    {
        /// <summary>Der Spieler des Kontos, oder <c>null</c>, wenn alles erlaubt ist.</summary>
        public static Guid? Mitglied
            => MitgliedFuerTests ?? (ServerSession.IsActive && !ServerSession.IsAdmin ? Session.CurrentModeratorId ?? Guid.Empty : null);

        internal static Guid? MitgliedFuerTests { get; set; }
    }
}
