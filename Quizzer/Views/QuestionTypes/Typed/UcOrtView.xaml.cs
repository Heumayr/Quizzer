using Quizzer.DataModels.Questions;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Quizzer.Views.QuestionTypes.Typed
{
    /// <summary>Bild und Ziel von „Wo ist das?" (M54). Hier steht nur die Umrechnung zwischen Klick und Anteil am Bild.</summary>
    public partial class UcOrtView : UserControl
    {
        public UcOrtView()
        {
            InitializeComponent();

            DataContextChanged += (_, e) =>
            {
                if (e.OldValue is OrtViewModel alt)
                    alt.PropertyChanged -= OnGeaendert;

                if (e.NewValue is OrtViewModel neu)
                    neu.PropertyChanged += OnGeaendert;

                ZeigeZiel();
            };
        }

        private OrtViewModel? Modell => DataContext as OrtViewModel;

        private void OnGeaendert(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(OrtViewModel.Ziel))
                ZeigeZiel();
        }

        private void Flaeche_SizeChanged(object sender, SizeChangedEventArgs e) => ZeigeZiel();

        private void Flaeche_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (Flaeche.ActualWidth <= 0 || Flaeche.ActualHeight <= 0)
                return;

            var stelle = e.GetPosition(Flaeche);

            Modell?.SetzeZiel(new Bildpunkt(
                Math.Clamp(stelle.X / Flaeche.ActualWidth, 0, 1),
                Math.Clamp(stelle.Y / Flaeche.ActualHeight, 0, 1)));
        }

        /// <summary>Die Fläche ist genau so groß wie das ausgelegte Bild - ein Anteil genügt.</summary>
        private void ZeigeZiel()
        {
            Marke.Visibility = Modell is { Ziel: not null, Kartenbild: not null } ? Visibility.Visible : Visibility.Collapsed;

            if (Modell?.Ziel is not { } ziel)
                return;

            Canvas.SetLeft(Marke, ziel.X * Flaeche.ActualWidth - Marke.Width / 2);
            Canvas.SetTop(Marke, ziel.Y * Flaeche.ActualHeight - Marke.Height / 2);
        }
    }
}
