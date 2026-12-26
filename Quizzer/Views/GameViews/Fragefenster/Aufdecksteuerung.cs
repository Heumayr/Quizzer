using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>
    /// Die Aufdeckfrage in der Hand der Spielleitung (M78, Nutzerwunsch 2026-12-26: „besser steuerbar"): die Stärke von Hand, einzelne
    /// Flächen und die gezeigte Stelle per Klick ins Bild, das Bild wegnehmen, und die Automatik, die beim Buzzern anhält.
    /// <para>
    /// <b>Nichts davon schreibt in die Frage oder rechnet Punkte</b> - die hängen wie immer am Schritt. Was von Hand eingestellt ist,
    /// gilt für den laufenden Schritt; aufgedeckte Flächen und die Stelle bleiben bis zum Ende der Frage.
    /// </para>
    /// </summary>
    public sealed class Aufdecksteuerung : UcViewModelBase
    {
        private readonly IAufdeckFenster fenster;
        private readonly HashSet<int> aufgedeckt = [];
        private readonly DispatcherTimer takt;

        private QuestionBase? gelesen;
        private RevealOptions optionen = new();
        private int sekunden;
        private double? vonHand;
        private (double X, double Y)? stelle;
        private bool ausgeblendet;
        private bool laeuft;
        private bool vomBuzzerAngehalten;
        private bool vomBuzzerAusgeblendet;
        private TimeSpan imSchritt;
        private DateTime letzterTakt;

        internal Aufdecksteuerung(IAufdeckFenster fenster)
        {
            this.fenster = fenster;
            takt = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
            takt.Tick += (_, _) => Takt(DateTime.UtcNow);
        }

        /// <summary>Das Bild ist neu zu zeichnen, ohne dass der Schritt gewechselt hat.</summary>
        public event EventHandler? Geaendert;

        private RevealQuestion? Frage
        {
            get
            {
                if (!ReferenceEquals(gelesen, fenster.Question))
                {
                    gelesen = fenster.Question;
                    optionen = RevealOptions.Parse((gelesen as RevealQuestion)?.OptionsJson);
                    sekunden = optionen.AutoSeconds;
                }

                return gelesen as RevealQuestion;
            }
        }

        private static bool IstAufdeckschritt(QuestionStepResource? s) => s is { IsStart: false, IsFinish: false, IsQuestionOnly: false };

        private bool AmBild => Frage != null && IstAufdeckschritt(fenster.CurrentStep);

        // --- Was die Ansichten zeichnen ---

        /// <summary>
        /// Der Zustand des Bildes auf einem Schritt. Was von Hand eingestellt ist und wie weit die Automatik ist, gilt nur für den
        /// laufenden - „Als Nächstes" zeigt, was der nächste Schritt wirklich bringt.
        /// </summary>
        internal Aufdeckzustand ZustandFuer(QuestionStepResource? schritt, int gezeigt, int schritte)
        {
            var frage = Frage ?? throw new InvalidOperationException("Keine Aufdeckfrage.");
            var laufend = ReferenceEquals(schritt, fenster.CurrentStep);
            var aufgeloest = schritt?.IsFinish == true;
            var flaechen = RevealAreas.Parse(frage.AreasJson);

            return Aufdeckzustand.Aus(frage) with
            {
                Anteil = laufend && !aufgeloest && vonHand is { } hand
                    ? hand
                    : RevealProgress.Share(optionen, schritte, gezeigt + (laufend ? Fortschritt : 0), aufgeloest),
                Verdeckt = aufgeloest
                    ? []
                    : [.. flaechen.Select((f, i) => (Nummer: i, Flaeche: f))
                        .Where(f => RevealAreas.SchrittVon(f.Flaeche, f.Nummer) >= gezeigt && !aufgedeckt.Contains(f.Nummer))],
                FokusX = stelle?.X ?? optionen.FocusX,
                FokusY = stelle?.Y ?? optionen.FocusY,
                Ausgeblendet = laufend && ausgeblendet && !aufgeloest,
                Aufgeloest = aufgeloest,
            };
        }

        /// <summary>Wie weit die fließende Automatik zwischen diesem und dem nächsten Schritt ist.</summary>
        private double Fortschritt
            => optionen.Smooth && AmBild && Frage!.Mode != RevealMode.Areas && IstAufdeckschritt(fenster.NextStep)
                ? Math.Clamp(imSchritt.TotalSeconds / Math.Max(sekunden, 1), 0, 1)
                : 0;

        // --- Karte im Fragefenster ---

        public Visibility Sichtbarkeit => Frage != null ? Visibility.Visible : Visibility.Collapsed;

        public Visibility StaerkeVisibility => Sichtbar(Frage is { Mode: not RevealMode.Areas });

        public Visibility FlaechenVisibility => Sichtbar(Frage is { Mode: RevealMode.Areas });

        public Visibility StelleVisibility => Sichtbar(Frage is { Mode: RevealMode.Zoom or RevealMode.Spotlight });

        private static Visibility Sichtbar(bool wert) => wert ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Wie viel noch verschleiert ist, in Prozent; Ziehen stellt es von Hand und hält die Automatik an.</summary>
        public double Verschleierung
        {
            get => Math.Round(100 * (vonHand ?? AnteilImSchritt));
            set
            {
                if (!AmBild || Math.Abs(value - Verschleierung) < 0.5)
                    return;

                Halte();
                vonHand = Math.Clamp(value / 100, 0, 1);
                Zeichne();
            }
        }

        private double AnteilImSchritt
        {
            get
            {
                if (Frage is not { } frage || fenster.CurrentStep is not { } schritt)
                    return 1;

                var schritte = frage.OrderedSteps.Where(IstAufdeckschritt).ToList();

                return RevealProgress.Share(optionen, schritte.Count, schritte.IndexOf(schritt) + 1 + Fortschritt, schritt.IsFinish);
            }
        }

        public bool Bedienbar => AmBild && !fenster.IsDone;

        public string StaerkeText => vonHand != null
            ? $"Verschleiert: {Verschleierung:0} % (von Hand)"
            : $"Verschleiert: {Verschleierung:0} %";

        public int Sekunden
        {
            get
            {
                _ = Frage;
                return Math.Max(sekunden, 1);
            }
            set
            {
                // Der Anteil am Schritt bleibt stehen - sonst spränge das Bild beim Ziehen am Regler.
                var anteil = imSchritt.TotalSeconds / Sekunden;
                sekunden = Math.Clamp(value, 1, RevealOptions.MaxAutoSeconds);
                imSchritt = TimeSpan.FromSeconds(anteil * sekunden);
                OnPropertyChanged();
                OnPropertyChanged(nameof(SekundenText));
            }
        }

        public string SekundenText => $"{Sekunden} s je Schritt" + (optionen.Smooth && Frage?.Mode != RevealMode.Areas ? ", fließend" : string.Empty);

        public string AutomatikText => laeuft ? "Automatik anhalten" : vomBuzzerAngehalten ? "Automatik fortsetzen" : "Automatik starten";

        public string AusblendenText => ausgeblendet ? "Bild wieder zeigen" : "Bild ausblenden";

        public bool Laeuft => laeuft;

        private RelayCommand? automatikCommand;

        public ICommand AutomatikCommand => automatikCommand ??= new RelayCommand(
            _ => { if (laeuft) Halte(); else Starte(); },
            _ => laeuft || KannLaufen);

        private RelayCommand? ausblendenCommand;

        public ICommand AusblendenCommand => ausblendenCommand ??= new RelayCommand(
            _ =>
            {
                ausgeblendet = !ausgeblendet;
                vomBuzzerAusgeblendet = false;
                Zeichne();
            },
            _ => Bedienbar);

        private RelayCommand? wieImSchrittCommand;

        /// <summary>Nimmt alles zurück, was von Hand geändert ist.</summary>
        public ICommand WieImSchrittCommand => wieImSchrittCommand ??= new RelayCommand(
            _ =>
            {
                vonHand = null;
                stelle = null;
                aufgedeckt.Clear();
                Zeichne();
            },
            _ => Bedienbar && (vonHand != null || stelle != null || aufgedeckt.Count > 0));

        /// <summary>
        /// Ein Klick ins Bild der Spielleitung: bei Flächen deckt er die getroffene auf und beim zweiten Mal wieder zu, bei Ausschnitt
        /// und Lichtkegel rückt er die Stelle dorthin.
        /// </summary>
        internal void KlickAuf(double x, double y)
        {
            if (!Bedienbar || ausgeblendet || Frage is not { } frage)
                return;

            if (frage.Mode is RevealMode.Zoom or RevealMode.Spotlight)
            {
                stelle = (x, y);
                Zeichne();
                return;
            }

            if (frage.Mode != RevealMode.Areas)
                return;

            var flaechen = RevealAreas.Parse(frage.AreasJson);
            var gezeigt = frage.OrderedSteps.Where(IstAufdeckschritt).ToList().IndexOf(fenster.CurrentStep!) + 1;
            var einheit = new Bildlage(0, 0, 1, 1);

            var treffer = Enumerable.Range(0, flaechen.Count)
                .Where(i => RevealAreas.SchrittVon(flaechen[i], i) >= gezeigt && RevealFormen.Trifft(flaechen[i], x, y, einheit))
                .ToList();

            if (treffer.Count == 0)
                return;

            // Liegen mehrere übereinander, fällt mit jedem Klick die oberste; erst wenn alle weg sind, deckt einer wieder zu.
            var oberste = treffer.FindLast(i => !aufgedeckt.Contains(i));

            if (treffer.Any(i => !aufgedeckt.Contains(i)))
                aufgedeckt.Add(oberste);
            else
                aufgedeckt.ExceptWith(treffer);

            Zeichne();
        }

        // --- Automatik ---

        /// <summary>Auf dem Startbildschirm nicht: die Frage ist noch nicht vorgelesen. Vom letzten Schritt führt nur die Hand zur Auflösung.</summary>
        private bool KannLaufen => Frage != null && !fenster.IsDone && !fenster.VorphaseLaeuft
            && fenster.CurrentStep is { IsStart: false } && IstAufdeckschritt(fenster.NextStep);

        internal void Starte()
        {
            if (!KannLaufen)
                return;

            vomBuzzerAngehalten = false;
            vomBuzzerAusgeblendet = false;
            ausgeblendet = false;
            vonHand = null;
            laeuft = true;
            letzterTakt = DateTime.UtcNow;
            takt.Start();

            // Von der Frage aus steht noch kein Bild - das erste kommt sofort.
            if (!AmBild)
                fenster.Weiter();

            Zeichne();
        }

        private void Halte()
        {
            takt.Stop();
            laeuft = false;
            vomBuzzerAngehalten = false;
            Melde();
        }

        /// <summary>Ein Takt der Automatik; <c>internal</c>, weil ohne Dispatcher-Schleife keiner kommt - ein Test treibt sie selbst.</summary>
        internal void Takt(DateTime jetzt)
        {
            if (!laeuft)
                return;

            imSchritt += jetzt > letzterTakt ? jetzt - letzterTakt : TimeSpan.Zero;
            letzterTakt = jetzt;

            if (imSchritt.TotalSeconds >= Sekunden)
            {
                // Der Schrittwechsel setzt die Zeit zurück und hält auf dem letzten Schritt an. Der Takt ruht so lange: eine
                // Rückfrage davor stünde sonst zehnmal in der Sekunde da.
                var vorher = fenster.CurrentStep;
                takt.Stop();
                fenster.Weiter();

                if (ReferenceEquals(vorher, fenster.CurrentStep))
                    Halte();
                else if (laeuft)
                    takt.Start();

                return;
            }

            if (Fortschritt > 0)
                Zeichne();
        }

        // --- Was im Fragefenster geschieht ---

        /// <summary>
        /// Am Beamer steht ein anderer Schritt. Läuft <b>vor</b> dem Neuzeichnen und meldet <see cref="Geaendert"/> nicht: die alte Ansicht
        /// geht gerade und soll dabei nicht zurückspringen.
        /// </summary>
        internal void SchrittGewechselt(QuestionStepResource? vorher)
        {
            if (Frage == null)
                return;

            vonHand = null;
            imSchritt = TimeSpan.Zero;
            ausgeblendet = false;
            vomBuzzerAusgeblendet = false;
            vomBuzzerAngehalten = false;

            if (optionen.AutoStart && !laeuft && AmBild && vorher is { IsQuestionOnly: true } && KannLaufen)
            {
                laeuft = true;
                letzterTakt = DateTime.UtcNow;
                takt.Start();
            }
            else if (laeuft && (!KannLaufen || fenster.CurrentStep is { IsQuestionOnly: true }))
            {
                takt.Stop();
                laeuft = false;
            }

            Melde();
            CommandManager.InvalidateRequerySuggested();
        }

        /// <summary>Jemand hat gebuzzert: anhalten, und auf Wunsch der Frage das Bild wegnehmen.</summary>
        internal void Gebuzzert()
        {
            if (Frage == null)
                return;

            if (laeuft)
            {
                takt.Stop();
                laeuft = false;
                vomBuzzerAngehalten = true;
            }

            if (optionen.HideOnBuzz && Bedienbar && !ausgeblendet)
            {
                ausgeblendet = true;
                vomBuzzerAusgeblendet = true;
            }

            Zeichne();
        }

        /// <summary>„Runde zurücksetzen": die anderen dürfen wieder raten - was der Buzzer angehalten oder verdeckt hat, geht weiter.</summary>
        internal void NeueRunde()
        {
            if (Frage == null)
                return;

            // Kommt aus dem Ereignis des Buzzer-Servers, nicht unbedingt vom Oberflächen-Thread.
            _ = RunOnUiAsync(() =>
            {
                if (vomBuzzerAusgeblendet)
                {
                    ausgeblendet = false;
                    vomBuzzerAusgeblendet = false;
                }

                if (vomBuzzerAngehalten)
                    Starte();
                else
                    Zeichne();
            });
        }

        /// <summary>Die Zelle ist abgeschlossen oder das Fenster geht zu.</summary>
        internal void Beende() => Halte();

        private void Zeichne()
        {
            Geaendert?.Invoke(this, EventArgs.Empty);
            Melde();
        }

        private void Melde()
        {
            OnPropertyChanged(nameof(Sichtbarkeit));
            OnPropertyChanged(nameof(StaerkeVisibility));
            OnPropertyChanged(nameof(FlaechenVisibility));
            OnPropertyChanged(nameof(StelleVisibility));
            OnPropertyChanged(nameof(Verschleierung));
            OnPropertyChanged(nameof(StaerkeText));
            OnPropertyChanged(nameof(Bedienbar));
            OnPropertyChanged(nameof(Sekunden));
            OnPropertyChanged(nameof(SekundenText));
            OnPropertyChanged(nameof(AutomatikText));
            OnPropertyChanged(nameof(AusblendenText));
            OnPropertyChanged(nameof(Laeuft));
        }
    }
}
