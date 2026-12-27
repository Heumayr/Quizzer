using System.Runtime.InteropServices;

namespace Quizzer.Base
{
    /// <summary>
    /// Hält Rechner und Bildschirme wach, solange ein Spiel offen ist (M82): sonst wird mitten in einer langen Runde der Beamer dunkel,
    /// oder der Laptop schläft ein und alle Telefone verlieren die Verbindung.
    /// <para>
    /// Windows merkt sich den Wunsch <b>je Thread</b> - an- und abgemeldet wird deshalb beides vom Oberflächen-Thread. Endet das
    /// Programm, gilt er nicht mehr; an den Energieeinstellungen ändert sich nichts.
    /// </para>
    /// </summary>
    public static class Wachhalten
    {
        private const uint Dauerhaft = 0x80000000;
        private const uint RechnerWach = 0x00000001;
        private const uint BildschirmWach = 0x00000002;

        /// <summary>Der Weg zu Windows; ein Test setzt einen Mitschnitt.</summary>
        internal static Action<bool> Setzer { get; set; } = SetzeInWindows;

        public static void An() => Setzer(true);

        public static void Aus() => Setzer(false);

        internal static void Reset() => Setzer = SetzeInWindows;

        private static void SetzeInWindows(bool wach)
            => _ = SetThreadExecutionState(wach ? Dauerhaft | RechnerWach | BildschirmWach : Dauerhaft);

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint esFlags);
    }
}
