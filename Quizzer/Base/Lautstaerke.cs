using Quizzer.DataModels;
using System.IO;

namespace Quizzer.Base
{
    /// <summary>
    /// Wie laut Ton und Video aus den Fragen spielen (M82) - ein Wert für alle Fenster, über das Programmende hinaus. Die kurzen
    /// Signale (<see cref="Klang"/>) regelt er nicht, Windows spielt sie immer gleich laut.
    /// </summary>
    public sealed class Lautstaerke : UcViewModelBase
    {
        /// <summary>Erst eine halbe Sekunde nach dem letzten Zug wird geschrieben - ein Ziehen am Regler sind Dutzende Werte.</summary>
        internal static readonly TimeSpan Ruhe = TimeSpan.FromMilliseconds(500);

        private readonly Timer speichern;
        private int prozent;

        internal Lautstaerke()
        {
            prozent = Math.Clamp(UserSettings.Load().Lautstaerke, 0, 100);
            speichern = new Timer(_ => Speichere());
        }

        /// <summary>Für die Bindungen in den Fenstern.</summary>
        public static Lautstaerke Aktuell { get; } = new();

        /// <summary>0 bis 100, wie am Regler.</summary>
        public int Prozent
        {
            get => prozent;
            set
            {
                var neu = Math.Clamp(value, 0, 100);

                if (neu == prozent)
                    return;

                prozent = neu;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Anteil));
                speichern.Change(Ruhe, Timeout.InfiniteTimeSpan);
            }
        }

        /// <summary>0 bis 1, wie <c>MediaElement.Volume</c>.</summary>
        public double Anteil => prozent / 100d;

        private void Speichere()
        {
            try
            {
                UserSettings.SaveLautstaerke(prozent);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nicht gemerkt ist kein Grund, den Abend zu stören; leiser ist es ja geworden.
                Fehlerprotokoll.Schreibe("Lautstärke", ex.Message);
            }
        }
    }
}
