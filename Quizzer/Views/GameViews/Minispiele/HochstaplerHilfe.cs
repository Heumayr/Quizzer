using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using System.Windows;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Hochstapler im Fragefenster (F-M53-1): wer es ist und wie der Begriff heisst, steht ab dem Start der Runde hier beim
    /// Spielleiter - nie am Beamer und auf keinem Telefon.
    /// </summary>
    public sealed class HochstaplerHilfe : UcViewModelBase
    {
        private readonly MinispielSteuerung minispiel;

        internal HochstaplerHilfe(MinispielSteuerung minispiel) => this.minispiel = minispiel;

        public Visibility HochstaplerVisibility
            => minispiel.SteuerungVisibility == Visibility.Visible && minispiel.Minispiel?.Kind == MinigameKind.Impostor
                ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Nur im Spielleiterfenster, nie am Beamer.</summary>
        public string HochstaplerText
            => minispiel.BuzzerControlsViewModel?.MinigameState?.Lenke(r => (r as ImpostorRules)?.Geheimnis) is { } geheim
                ? $"Nur für dich: {Name(geheim.Hochstapler)} ist der Hochstapler. Der Begriff: „{geheim.Begriff}“"
                : "Wer der Hochstapler ist, erscheint hier mit dem Start der Runde.";

        /// <summary>Aus der Vorbereitung und aus dem Ablauf: Text und Sichtbarkeit neu lesen.</summary>
        internal void Geaendert()
        {
            OnPropertyChanged(nameof(HochstaplerText));
            OnPropertyChanged(nameof(HochstaplerVisibility));
        }

        private string Name(Guid id)
            => minispiel.Coordinate?.Game?.Players.FirstOrDefault(p => p?.Id == id)?.CalculatedDisplayName ?? "?";
    }
}
