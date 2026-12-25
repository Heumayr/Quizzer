using System.Windows;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>
    /// Das Bewertungsfenster neben der Frage: es geht einmal auf, wird danach nach vorn geholt und schließt mit der Frage - bliebe
    /// es stehen, schriebe ein spätes „Speichern" auf die vorige Zelle. Hat es die Zelle abgeschlossen, folgt das Fragefenster.
    /// </summary>
    internal sealed class Bewertungsfenster
    {
        private readonly Func<PlayersResultViewModel?> ergebnisse;
        private readonly Func<Task> schliesseZelleAb;

        private PlayersResultView? fenster;

        /// <summary>
        /// P3-2: „Speichern und Zelle abschließen“ schließt das Bewertungsfenster, dessen <c>Closed</c> speichert die Zelle als
        /// erledigt - ein <c>async void</c>. Das Schließen der Frage wartet darauf, sonst rechnete das Spielfenster davor weiter.
        /// </summary>
        private Task abschlussGespeichert = Task.CompletedTask;

        internal Bewertungsfenster(Func<PlayersResultViewModel?> ergebnisse, Func<Task> schliesseZelleAb)
        {
            this.ergebnisse = ergebnisse;
            this.schliesseZelleAb = schliesseZelleAb;
        }

        internal void Zeige()
        {
            if (fenster != null)
            {
                if (fenster.WindowState == WindowState.Minimized)
                    fenster.WindowState = WindowState.Normal;

                fenster.Activate();
                return;
            }

            fenster = new PlayersResultView { DataContext = ergebnisse() };
            fenster.Closed += async (_, _) =>
            {
                abschlussGespeichert = SchliesseZelleNachBewertungAsync();
                await abschlussGespeichert;

                fenster = null;
            };
            fenster.Show();
        }

        internal void Schliesse()
        {
            var offen = fenster;

            fenster = null;
            offen?.Close();
        }

        /// <summary>
        /// Bis die Zelle gespeichert ist: ein laufendes Abschließen des Bewertungsfensters schließt erst sich und damit die
        /// Zelle (P11-1).
        /// </summary>
        internal async Task WarteAufAbschlussAsync()
        {
            await (ergebnisse()?.LaufendesAbschliessen ?? Task.CompletedTask);
            await abschlussGespeichert;
        }

        /// <summary>
        /// Schließt die Zelle ab, wenn das Bewertungsfenster abgeschlossen hat. Erst nach seinem laufenden Abschließen gefragt
        /// (P11-1): schloss das Fenster, während es speicherte, war die Antwort noch „nein“, und die Zelle blieb unerledigt.
        /// </summary>
        private async Task SchliesseZelleNachBewertungAsync()
        {
            if (ergebnisse() is not { } ergebnis)
                return;

            await ergebnis.LaufendesAbschliessen;

            if (ergebnis.IsDoneAndShowFinishState)
                await schliesseZelleAb();
        }
    }
}
