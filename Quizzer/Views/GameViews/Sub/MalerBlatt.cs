using Quizzer.DataModels.Questions.Minispiele;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>Ein Strich am Beamer - unveraenderlich; waechst er, kommt ein neuer an seine Stelle.</summary>
    public sealed record MalerLinie(int Nummer, Brush Farbe, double Staerke, PointCollection Punkte);

    /// <summary>Das Bild des Montagsmalers, wie es der Beamer Zug fuer Zug zeigt (M53). Geprueft hat jeden Zug schon der Server.</summary>
    public sealed class MalerBlatt
    {
        private static readonly IReadOnlyList<Brush> Farben = MalerBild.Farben.Select(Pinsel).ToList();

        internal MalerBlatt(IEnumerable<MalerStrich>? striche = null)
        {
            foreach (var strich in striche ?? [])
                Zeichne(strich);
        }

        public ObservableCollection<MalerLinie> Linien { get; } = [];

        internal void Wende(MalerZug zug)
        {
            ArgumentNullException.ThrowIfNull(zug);

            if (zug.Schritt == MalerSchritt.Leeren)
                Linien.Clear();
            else if (zug.Schritt == MalerSchritt.Zurueck && Linien.Count > 0)
                Linien.RemoveAt(Linien.Count - 1);
            else if (zug.Strich is { } strich)
                Zeichne(strich);
        }

        private void Zeichne(MalerStrich strich)
        {
            var fortsetzung = Linien.Count > 0 && Linien[^1].Nummer == strich.Nummer;
            var punkte = fortsetzung ? new PointCollection(Linien[^1].Punkte) : [];

            for (var i = 0; i + 1 < strich.Punkte.Count; i += 2)
                punkte.Add(new Point(strich.Punkte[i], strich.Punkte[i + 1]));

            // Ein einzelner Punkt braucht eine Linie, sonst zeichnet WPF nichts.
            if (punkte.Count == 1)
                punkte.Add(new Point(punkte[0].X + 0.1, punkte[0].Y));

            punkte.Freeze();
            var linie = new MalerLinie(strich.Nummer, Farben[strich.Farbe], MalerBild.Staerken[strich.Staerke], punkte);

            if (fortsetzung)
                Linien[^1] = linie;
            else
                Linien.Add(linie);
        }

        private static Brush Pinsel(string wert)
        {
            var pinsel = new SolidColorBrush((Color)ColorConverter.ConvertFromString(wert));
            pinsel.Freeze();
            return pinsel;
        }
    }
}
