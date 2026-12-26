using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>Ein Eintrag einer Auswahlliste.</summary>
    public sealed record Auswahl<T>(T Wert, string Name);

    /// <summary>Der eigene Wert eines Aufdeckschritts, in Prozent.</summary>
    public sealed class Aufdeckstufe(int nummer, double prozent, Action melde) : UcViewModelBase
    {
        private double prozent = prozent;

        public string Text => $"Schritt {nummer}: {prozent:0} %";

        public double Prozent
        {
            get => prozent;
            set
            {
                if (prozent == value)
                    return;

                prozent = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Text));
                melde();
            }
        }
    }

    /// <summary>
    /// Die Regler des Aufdeck-Editors (M78). Hält die Werte bis „Übernehmen" und sagt, welche Regler zur gewählten Art gehören -
    /// gezeichnet wird im Fenster.
    /// </summary>
    public sealed class AufdeckEinstellungen : UcViewModelBase
    {
        internal const int HoechsteSchrittzahl = 20;

        private RevealMode art;
        private double staerke = 40;
        private int schritte = 4;
        private RevealOptions optionen = new();

        /// <summary>Etwas hat sich geändert, das man am Bild sieht.</summary>
        internal event Action? Geaendert;

        internal void Lade(RevealQuestion frage)
        {
            var vorhanden = frage.Steps.Count(s => !s.IsStart && !s.IsFinish);

            art = frage.Mode;
            staerke = frage.BlurStart <= 0 ? 40 : frage.BlurStart;
            schritte = Math.Clamp(vorhanden == 0 ? 4 : vorhanden, 1, HoechsteSchrittzahl);
            optionen = RevealOptions.Parse(frage.OptionsJson);

            // Eine neue Frage beginnt, wie der Regler es sagt. Bestehende bleiben, wie sie gespielt wurden: dort ist der erste
            // Schritt schon eine Stufe klarer.
            if (vorhanden == 0 && string.IsNullOrWhiteSpace(frage.ImageFileName))
                optionen = optionen with { StartAtFull = true };

            BaueStufen();
            OnPropertyChanged(string.Empty);
        }

        internal RevealOptions Optionen => optionen with
        {
            Stages = optionen.Curve == RevealCurve.Custom ? [.. Stufen.Select(s => s.Prozent / 100)] : null,
        };

        public RevealMode Art
        {
            get => art;
            set
            {
                art = value;
                OnPropertyChanged(string.Empty);
                Geaendert?.Invoke();
            }
        }

        private void Setze(RevealOptions neu, [CallerMemberName] string? name = null)
        {
            if (neu == optionen)
                return;

            optionen = neu;
            OnPropertyChanged(name);
            OnPropertyChanged(name + "Text");
            Geaendert?.Invoke();
        }

        // --- Stärke und Schritte ---

        public double Staerke
        {
            get => staerke;
            set
            {
                staerke = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StaerkeText));
                Geaendert?.Invoke();
            }
        }

        public string StaerkeText => art switch
        {
            RevealMode.Pixelate => $"Wie grob am Anfang? Stärke {staerke:0}, {Bloecke} Klötzchen nebeneinander",
            RevealMode.Areas => $"Wie stark verschleiert die Decke? Stärke {staerke:0}",
            _ => $"Wie unscharf am Anfang? Stärke {staerke:0}",
        };

        private int Bloecke => Math.Max(2, (int)Math.Round(RevealAreas.Bezugsbreite / Math.Max(staerke, 1)));

        public double Zoomfaktor
        {
            get => optionen.ZoomFactor;
            set => Setze(optionen with { ZoomFactor = value });
        }

        public string ZoomfaktorText => $"Wie stark vergrößert am Anfang? {Zoomfaktor:0}-fach";

        public double Lichtradius
        {
            get => Math.Round(optionen.LightRadius * 100);
            set => Setze(optionen with { LightRadius = value / 100 });
        }

        public string LichtradiusText => $"Wie groß ist der Lichtkegel am Anfang? {2 * Lichtradius:0} % der Bildbreite";

        public int Schritte
        {
            get => schritte;
            set
            {
                schritte = value;
                BaueStufen();
                OnPropertyChanged();
                OnPropertyChanged(nameof(SchritteText));
                Geaendert?.Invoke();
            }
        }

        public string SchritteText => $"In wie vielen Schritten? {schritte}";

        // --- Verlauf ---

        public IReadOnlyList<Auswahl<RevealCurve>> Verlaeufe { get; } =
        [
            new(RevealCurve.Even, "Gleichmäßig"),
            new(RevealCurve.SlowStart, "Lange schwer, am Ende schnell klar"),
            new(RevealCurve.FastStart, "Schnell erkennbar, dann nur Feinheiten"),
            new(RevealCurve.Custom, "Jeden Schritt selbst einstellen"),
        ];

        public RevealCurve Verlauf
        {
            get => optionen.Curve;
            set
            {
                // Die eigenen Werte beginnen dort, wo der bisherige Verlauf stand - nicht bei null.
                if (value == RevealCurve.Custom && optionen.Curve != RevealCurve.Custom)
                    FuelleStufen(RevealProgress.Stages(optionen, schritte));

                Setze(optionen with { Curve = value });
                OnPropertyChanged(nameof(StufenVisibility));
                OnPropertyChanged(nameof(VerlaufsreglerVisibility));
            }
        }

        public ObservableCollection<Aufdeckstufe> Stufen { get; } = [];

        private void BaueStufen()
        {
            var werte = optionen.Curve == RevealCurve.Custom && Stufen.Count > 0
                ? [.. Stufen.Select(s => s.Prozent / 100)]
                : RevealProgress.Stages(optionen, schritte).ToList();

            FuelleStufen([.. Enumerable.Range(0, schritte).Select(i => i < werte.Count ? werte[i] : 0)]);
        }

        private void FuelleStufen(IReadOnlyList<double> werte)
        {
            Stufen.Clear();

            for (var i = 0; i < werte.Count; i++)
                Stufen.Add(new(i + 1, Math.Round(werte[i] * 100), () => Geaendert?.Invoke()));
        }

        public bool VolleStaerkeZuerst
        {
            get => optionen.StartAtFull;
            set => Setze(optionen with { StartAtFull = value });
        }

        public double Rest
        {
            get => Math.Round(optionen.Remainder * 100);
            set => Setze(optionen with { Remainder = value / 100 });
        }

        public string RestText => Rest <= 0 ? "Im letzten Schritt ist das Bild ganz klar" : $"Im letzten Schritt bleiben noch {Rest:0} %, klar erst zur Auflösung";

        // --- Stelle ---

        internal (double X, double Y) Stelle
        {
            get => (optionen.FocusX, optionen.FocusY);
            set => Setze(optionen with { FocusX = value.X, FocusY = value.Y });
        }

        // --- Aussehen ---

        public IReadOnlyList<Auswahl<RevealTint>> Farben { get; } =
        [
            new(RevealTint.None, "Echte Farben"),
            new(RevealTint.Gray, "Schwarzweiß bis zur Auflösung"),
            new(RevealTint.Inverted, "Umgekehrte Farben bis zur Auflösung"),
        ];

        public RevealTint Farbe
        {
            get => optionen.Tint;
            set => Setze(optionen with { Tint = value });
        }

        public IReadOnlyList<Auswahl<RevealCover>> Decken { get; } =
        [
            new(RevealCover.Black, "Schwarz"),
            new(RevealCover.Pixelate, "Verpixelt"),
            new(RevealCover.Blur, "Unscharf"),
        ];

        public RevealCover Decke
        {
            get => optionen.Cover;
            set
            {
                Setze(optionen with { Cover = value });
                OnPropertyChanged(nameof(StaerkeVisibility));
            }
        }

        // --- Am Spielabend ---

        public int Sekunden
        {
            get => optionen.AutoSeconds;
            set => Setze(optionen with { AutoSeconds = value });
        }

        public string SekundenText => $"Automatik: {Sekunden} s je Schritt";

        public bool StartetVonSelbst
        {
            get => optionen.AutoStart;
            set => Setze(optionen with { AutoStart = value });
        }

        public bool Fliessend
        {
            get => optionen.Smooth;
            set => Setze(optionen with { Smooth = value });
        }

        public bool BeimBuzzernWeg
        {
            get => optionen.HideOnBuzz;
            set => Setze(optionen with { HideOnBuzz = value });
        }

        // --- Kacheln: nur Vorgaben für den Knopf, nichts davon steht in der Frage ---

        private int spalten = 5;
        private int zeilen = 4;
        private int kachelschritte = 5;

        public int Spalten { get => spalten; set { spalten = value; OnPropertyChanged(); OnPropertyChanged(nameof(KachelText)); } }

        public int Zeilen { get => zeilen; set { zeilen = value; OnPropertyChanged(); OnPropertyChanged(nameof(KachelText)); } }

        public int Kachelschritte { get => kachelschritte; set { kachelschritte = value; OnPropertyChanged(); OnPropertyChanged(nameof(KachelText)); } }

        public string KachelText => $"{Spalten} × {Zeilen} Kacheln in {Math.Min(Kachelschritte, Spalten * Zeilen)} Schritten";

        public IReadOnlyList<Auswahl<RevealTileOrder>> Reihenfolgen { get; } =
        [
            new(RevealTileOrder.Random, "Zufällig verteilt"),
            new(RevealTileOrder.OutsideIn, "Von außen nach innen"),
            new(RevealTileOrder.InsideOut, "Von innen nach außen"),
            new(RevealTileOrder.RowByRow, "Zeile für Zeile"),
        ];

        public RevealTileOrder Reihenfolge { get; set; }

        internal List<RevealArea> Kacheln() => RevealTiles.Create(Spalten, Zeilen, Kachelschritte, Reihenfolge, Random.Shared);

        // --- Was zur Art gehört ---

        public Visibility StufenartVisibility => Sichtbar(art != RevealMode.Areas);

        public Visibility ZeichnenVisibility => Sichtbar(art == RevealMode.Areas);

        public Visibility StaerkeVisibility => Sichtbar(art is RevealMode.Blur or RevealMode.Pixelate || art == RevealMode.Areas && Decke != RevealCover.Black);

        public Visibility ZoomVisibility => Sichtbar(art == RevealMode.Zoom);

        public Visibility LichtVisibility => Sichtbar(art == RevealMode.Spotlight);

        public Visibility StelleVisibility => Sichtbar(art is RevealMode.Zoom or RevealMode.Spotlight);

        public Visibility StufenVisibility => Sichtbar(Verlauf == RevealCurve.Custom);

        public Visibility VerlaufsreglerVisibility => Sichtbar(Verlauf != RevealCurve.Custom);

        private static Visibility Sichtbar(bool wert) => wert ? Visibility.Visible : Visibility.Collapsed;
    }
}
