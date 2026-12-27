using System.Windows;

namespace Quizzer.Base
{
    /// <summary>
    /// Ein Fenster neben einem anderen, das nur einmal offen ist: der zweite Klick holt es nach vorn. Es gehört dem Fenster
    /// daneben und geht mit ihm zu.
    /// </summary>
    internal sealed class Nebenfenster(Func<Window> neu)
    {
        private Window? offen;

        internal void Zeige(Window? besitzer)
        {
            if (offen == null)
            {
                offen = neu();
                offen.Owner = besitzer;
                offen.Closed += (_, _) => offen = null;
                offen.Show();
                return;
            }

            if (offen.WindowState == WindowState.Minimized)
                offen.WindowState = WindowState.Normal;

            offen.Activate();
        }
    }
}
