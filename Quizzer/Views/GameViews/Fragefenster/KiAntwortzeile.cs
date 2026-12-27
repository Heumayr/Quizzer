using Quizzer.Base;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Views.GameViews.Sub;
using System.Windows;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Eine Antwort und was die KI davon hält. Eine Karte dazu gibt es nur bei Abgaben vom Telefon.</summary>
    public sealed class KiAntwortzeile(string wer, string antwort, PlayerResultContext? karte) : UcViewModelBase
    {
        internal PlayerResultContext? Karte { get; } = karte;

        internal string Antwort { get; } = antwort;

        public string Text { get; } = wer.Length == 0 ? $"„{antwort}“" : $"{wer}: „{antwort}“";

        public KiAntworturteil? Urteil { get; private set; }

        public string Urteilswort => Urteil switch
        {
            KiAntworturteil.Gilt => "Gilt",
            KiAntworturteil.Grenzfall => "Grenzfall",
            KiAntworturteil.GiltNicht => "Gilt nicht",
            _ => "…",
        };

        public string Grund { get; private set; } = string.Empty;

        /// <summary>Angehakt wird sie als richtig vorgeschlagen.</summary>
        public bool Gewaehlt { get => field; set { field = value; OnPropertyChanged(); } }

        public Visibility WahlVisibility => Karte != null && Urteil != null ? Visibility.Visible : Visibility.Collapsed;

        internal void Setze(KiUrteil urteil)
        {
            (Urteil, Grund, Gewaehlt) = (urteil.Urteil, urteil.Grund, urteil.Urteil == KiAntworturteil.Gilt);
            OnPropertyChanged(string.Empty);
        }
    }
}
