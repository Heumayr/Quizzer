using Quizzer.Base;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>
    /// Wie weit das Spiel ist: Kopfzeile des Spielleiterfensters und das Spielende. Gezählt werden nur spielbare Zellen - der
    /// Rasteraufbau legt für jede Position eine Zeile an, auch für leere, und mit ihnen würde ein Spiel nie fertig.
    /// </summary>
    public sealed class Spielfortschritt : UcViewModelBase
    {
        private readonly Func<Game?> spiel;

        internal Spielfortschritt(Func<Game?> spiel) => this.spiel = spiel;

        public bool IstFertig => Gesamt > 0 && Gespielt == Gesamt;

        public int Gesamt => spiel()?.SpielbareZellen.Count() ?? 0;

        public int Gespielt => spiel()?.SpielbareZellen.Count(c => c.IsDone) ?? 0;

        /// <summary>Wie weit das Spiel ist, in einem Satz.</summary>
        public string Kopfzeile => Gesamt == 0 ? "Kein Spielfeld" : $"Frage {Math.Min(Gespielt + 1, Gesamt)} von {Gesamt}";

        public string OffenText => (Gesamt - Gespielt) switch
        {
            <= 0 => "Alle Fragen gespielt",
            1 => "Noch eine offen",
            var offen => $"Noch {offen} offen",
        };

        internal void Melde()
        {
            OnPropertyChanged(nameof(IstFertig));
            OnPropertyChanged(nameof(Gesamt));
            OnPropertyChanged(nameof(Gespielt));
            OnPropertyChanged(nameof(Kopfzeile));
            OnPropertyChanged(nameof(OffenText));
        }
    }
}
