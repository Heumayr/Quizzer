using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Erklaerbaer im Fragefenster (M35 C6): der Begriff steht nur hier, beim Spielleiter - er muss hoeren koennen,
    /// ob der Erklaerer ihn sagt - und „Verraten" wertet die Runde. Beim Montagsmaler (M53) ebenso.
    /// </summary>
    public sealed class ErklaerbaerHilfe : UcViewModelBase
    {
        private readonly MinispielSteuerung minispiel;

        internal ErklaerbaerHilfe(MinispielSteuerung minispiel) => this.minispiel = minispiel;

        private AsyncRelayCommand? verratenCommand;

        public ICommand VerratenCommand
            => verratenCommand ??= new AsyncRelayCommand(_ => (minispiel.Laufend as ErklaerbaerAblauf)?.VerratenAsync() ?? Task.CompletedTask);

        public Visibility ErklaerbaerVisibility
            => minispiel.SteuerungVisibility == Visibility.Visible && minispiel.Minispiel?.Kind is MinigameKind.ExplainIt or MinigameKind.Drawing
                ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Nur im Spielleiterfenster, nie am Beamer.</summary>
        public string ErklaerbaerBegriff
            => (minispiel.Laufend as ErklaerbaerAblauf)?.Begriff is { } begriff
                ? $"Begriff (nur für dich): {begriff}"
                : "Der Begriff erscheint hier mit dem Start der Runde.";

        /// <summary>Aus der Paarwahl und aus dem Ablauf: Begriff und Sichtbarkeit neu lesen.</summary>
        internal void Geaendert()
        {
            OnPropertyChanged(nameof(ErklaerbaerBegriff));
            OnPropertyChanged(nameof(ErklaerbaerVisibility));
        }
    }
}
