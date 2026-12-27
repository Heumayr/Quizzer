using Quizzer.Base;
using Quizzer.Views.GameViews.Sub;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Ergebnisfenster
{
    /// <summary>
    /// Wer mit seinen Tasten danebenlag und noch nicht bewertet ist (M82). Minuspunkte vergibt das Programm nie von selbst: hier
    /// steht, wen sie träfen, und ein Klick setzt „falsch" bei allen. Sonst blieb ein verlorener Einsatz leicht stehen.
    /// </summary>
    public sealed class FalscheAntworten : UcViewModelBase
    {
        private readonly Func<IEnumerable<PlayerResultContext>> karten;
        private RelayCommand? werteCommand;

        internal FalscheAntworten(Func<IEnumerable<PlayerResultContext>> karten) => this.karten = karten;

        private List<PlayerResultContext> Offen => [.. karten().Where(k => k.FalschUndOffen)];

        public Visibility Sichtbarkeit => Offen.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        public string Text => "Falsch und noch nicht bewertet: "
            + string.Join(", ", Offen.Select(k => $"{k.Player.CalculatedDisplayName} {k.PreviewWrongPoints:+0;−0;0}"));

        public string Knopf => Offen.Count switch
        {
            1 => "Falsch werten",
            2 => "Beide falsch werten",
            var n => $"Alle {n} falsch werten",
        };

        public ICommand WerteCommand => werteCommand ??= new RelayCommand(_ =>
        {
            foreach (var karte in Offen)
                karte.Suggestion = PlayerResultContext.ScoreSuggestion.Wrong;
        });

        internal void Melde()
        {
            OnPropertyChanged(nameof(Sichtbarkeit));
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(Knopf));
        }
    }
}
