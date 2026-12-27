using Quizzer.Base;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>
    /// Die Pause am Beamer (M82): deckt das Raster zu und sagt, wann es weitergeht. Der Punktestand bleibt daneben stehen. Die nächste
    /// Frage beendet sie von selbst.
    /// </summary>
    public sealed class Pausenbild : UcViewModelBase
    {
        /// <summary>Die Uhr; ein Test stellt sie.</summary>
        internal Func<DateTime> Jetzt { get; set; } = () => DateTime.Now;

        public bool Laeuft { get; private set; }

        public Visibility Sichtbarkeit => Laeuft ? Visibility.Visible : Visibility.Collapsed;

        public string Zeile { get; private set; } = string.Empty;

        public string KnopfText => Laeuft ? "Pause beenden" : "Pause";

        /// <summary>Ohne Angabe eine offene Pause, mit Minuten eine mit Uhrzeit. Läuft schon eine, endet sie - mit Minuten beginnt sie neu.</summary>
        public ICommand PauseCommand => field ??= new RelayCommand(minuten =>
        {
            if (int.TryParse(minuten as string, out var dauer))
                Beginne($"Weiter um {AufFuenfMinuten(Jetzt().AddMinutes(dauer)):HH:mm} Uhr");
            else if (Laeuft)
                Beende();
            else
                Beginne("Gleich geht es weiter");
        });

        internal void Beende()
        {
            if (!Laeuft)
                return;

            Laeuft = false;
            Melde();
        }

        private void Beginne(string zeile)
        {
            Zeile = zeile;
            Laeuft = true;
            Melde();
        }

        /// <summary>„Weiter um 20:45" merkt sich jeder, „20:43" niemand. Aufgerundet, damit die Pause nie kürzer ausfällt.</summary>
        private static DateTime AufFuenfMinuten(DateTime zeit)
        {
            var raster = TimeSpan.FromMinutes(5).Ticks;
            return new DateTime((zeit.Ticks + raster - 1) / raster * raster);
        }

        private void Melde()
        {
            OnPropertyChanged(nameof(Laeuft));
            OnPropertyChanged(nameof(Sichtbarkeit));
            OnPropertyChanged(nameof(Zeile));
            OnPropertyChanged(nameof(KnopfText));
        }
    }
}
