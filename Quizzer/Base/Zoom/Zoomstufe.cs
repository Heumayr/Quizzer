using Quizzer.DataModels;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using System.Windows.Media;

namespace Quizzer.Base.Zoom
{
    /// <summary>
    /// Die eine Vergrößerung für alle Fenster vor dem Spiel (M67). Gemerkt in den Einstellungen des Nutzers; die Fenster
    /// ziehen über <see cref="PropertyChanged"/> nach.
    /// </summary>
    public sealed class Zoomstufe : INotifyPropertyChanged
    {
        /// <summary>Unter 100 % gibt es nichts: der Zoom ist zum Lesen da, nicht zum Verkleinern.</summary>
        internal static readonly double[] Stufen = [1, 1.1, 1.25, 1.5, 1.75, 2, 2.5];

        private double faktor;

        private Zoomstufe()
        {
            faktor = NaechsteStufe(UserSettings.Load().Zoom);
            Skala = SkalaFuer(faktor);
            GroesserCommand = new RelayCommand(_ => Groesser());
            KleinerCommand = new RelayCommand(_ => Kleiner());
            ZuruecksetzenCommand = new RelayCommand(_ => Zuruecksetzen());
        }

        public static Zoomstufe Aktuell { get; } = new();

        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>1 = Originalgröße.</summary>
        public double Faktor
        {
            get => faktor;
            private set
            {
                if (faktor == value)
                    return;

                faktor = value;
                Skala = SkalaFuer(value);
                Merke(value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
            }
        }

        /// <summary>Dieselbe Vergrößerung als Transformation, geteilt von allen Fenstern und ihren Erklärungen.</summary>
        public Transform Skala { get; private set; }

        /// <summary>Etwa „125 %".</summary>
        public string Text => (faktor * 100).ToString("0", CultureInfo.InvariantCulture) + " %";

        public bool KannGroesser => faktor < Stufen[^1];

        public bool KannKleiner => faktor > Stufen[0];

        public ICommand GroesserCommand { get; }

        public ICommand KleinerCommand { get; }

        public ICommand ZuruecksetzenCommand { get; }

        public void Groesser() => Faktor = Stufen.FirstOrDefault(s => s > faktor, Stufen[^1]);

        public void Kleiner() => Faktor = Stufen.LastOrDefault(s => s < faktor, Stufen[0]);

        public void Zuruecksetzen() => Faktor = Stufen[0];

        /// <summary>Die Einstellungsdatei ist von Hand bearbeitbar - ein unsinniger Wert darf kein Fenster unbedienbar machen.</summary>
        internal static double NaechsteStufe(double wert)
            => double.IsFinite(wert) ? Stufen.MinBy(s => Math.Abs(s - wert)) : Stufen[0];

        private static Transform SkalaFuer(double wert)
        {
            var skala = new ScaleTransform(wert, wert);
            skala.Freeze();
            return skala;
        }

        private static void Merke(double wert)
        {
            try
            {
                UserSettings.SaveZoom(wert);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nicht merken koennen haelt den Zoom fuer diese Sitzung nicht auf.
            }
        }
    }
}
