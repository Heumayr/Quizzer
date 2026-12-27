using Quizzer.Base;
using Quizzer.Views.GameViews.Sub;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>
    /// Speichert die Siegerehrung, wie sie gerade am Beamer steht, als Bild (M82) - zum Verschicken in die Gruppe. Bis dahin
    /// fotografierte jemand die Leinwand ab.
    /// </summary>
    public sealed class Beamerbild : UcViewModelBase
    {
        /// <summary>Mindestbreite des Bildes: auch von einem kleinen Fenster soll es in voller Schärfe kommen.</summary>
        private const double Breite = 1920;

        private readonly ISpielleitung leitung;
        private readonly Beamerfenster beamer;

        internal Beamerbild(ISpielleitung leitung, Beamerfenster beamer)
        {
            this.leitung = leitung;
            this.beamer = beamer;
        }

        public ICommand SpeichernCommand => field ??= new RelayCommand(_ => Speichere(), _ => beamer.IstOffen && leitung.IsGameFinished);

        private void Speichere()
        {
            if (beamer.Fenster is not { } fenster)
                return;

            // Vor der Frage nach dem Ort: solange der Dialog offen ist, darf sich am Beamer etwas ändern.
            var bild = Lichte(fenster);
            var ziel = FilePicker.AskForSaveTarget("Siegerehrung als Bild speichern", Vorschlag(DateTime.Now), "Bild (*.png)|*.png");

            if (ziel == null)
                return;

            try
            {
                var kodierer = new PngBitmapEncoder();
                kodierer.Frames.Add(BitmapFrame.Create(bild));

                using var datei = File.Create(ziel);
                kodierer.Save(datei);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                UserPrompt.Inform($"Das Bild ließ sich nicht speichern: {e.Message}", "Als Bild speichern");
            }
        }

        private string Vorschlag(DateTime jetzt)
        {
            var tafel = leitung.StatsContext.Tafel switch
            {
                SiegerehrungTafel.Einzelwertung => "Einzelwertung",
                SiegerehrungTafel.Rueckblick => "Rückblick",
                SiegerehrungTafel.Verlauf => "Punkteverlauf",
                _ => "Sieger",
            };

            return $"{GamesViewModel.SaubererDateiname(leitung.Game?.Designation ?? string.Empty)} {jetzt:yyyy-MM-dd} {tafel}.png";
        }

        /// <summary>Der Inhalt des Fensters ohne Titelleiste, von Neuem gezeichnet statt vom Bildschirm abgegriffen.</summary>
        private static RenderTargetBitmap Lichte(Window fenster)
        {
            var inhalt = (FrameworkElement)VisualTreeHelper.GetChild(fenster, 0);
            var faktor = Math.Max(1, Breite / inhalt.ActualWidth);

            var bild = new RenderTargetBitmap(
                (int)Math.Ceiling(inhalt.ActualWidth * faktor), (int)Math.Ceiling(inhalt.ActualHeight * faktor),
                96 * faktor, 96 * faktor, PixelFormats.Pbgra32);
            bild.Render(inhalt);
            bild.Freeze();

            return bild;
        }
    }
}
