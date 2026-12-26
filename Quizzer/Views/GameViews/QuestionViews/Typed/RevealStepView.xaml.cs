using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.Views.GameViews.Fragefenster;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.QuestionViews.Typed
{
    /// <summary>
    /// Die Aufdeckfrage auf dem Bildschirm. Was zu sehen ist, sagt <see cref="Aufdecksteuerung"/>, gezeichnet wird in
    /// <see cref="Aufdeckbild"/>; hier stehen das Laden, die Meldung für die Spielleitung und der Klick ins Bild.
    /// </summary>
    public partial class RevealStepView : UserControlStepViewBase
    {
        private readonly Aufdeckbild bild = new();

        private Aufdecksteuerung? verbunden;
        private string? geladen;

        public RevealStepView()
        {
            InitializeComponent();
            Bildplatz.Children.Add(bild);

            DataContextChanged += (_, _) => Zeichne();
            Loaded += (_, _) => Zeichne();
        }

        private QuestionStepViewContext? Kontext => DataContext as QuestionStepViewContext;

        /// <summary>
        /// Beides fragen: die Vorlage setzt <c>IsMasterView</c> an der Ansicht unter Umständen erst nach dem Kontext, und bis zum
        /// nächsten Zeichnen fehlten dann Meldung und Ränder.
        /// </summary>
        private bool FuerLeitung => IsMasterView || Kontext?.IsMasterView == true;

        private void Zeichne()
        {
            Verbinde();
            Hinweis.Text = string.Empty;

            if (Kontext is not { Question: RevealQuestion frage } kontext || verbunden == null || !LadeBild(frage))
                return;

            var gezeigt = GezeigteSchritte();
            var zustand = verbunden.ZustandFuer(kontext.Step, gezeigt, kontext.LayoutReferenceSteps.Length);

            bild.Zeige(zustand with { MitHilfen = FuerLeitung });
            Bildplatz.Cursor = KlickWirkt ? Cursors.Hand : null;

            Melde(frage, zustand, gezeigt);
        }

        /// <summary>
        /// Hängt sich an die Steuerung der Frage. <b>Schwach</b>: die Steuerung lebt so lange wie das Fragefenster, die Ansichten
        /// wechseln mit jeder Vorlage, und keine von ihnen soll sie festhalten.
        /// </summary>
        private void Verbinde()
        {
            var steuerung = Kontext is { Owner: { } fenster, Question: RevealQuestion } ? fenster.Aufdecken : null;

            if (ReferenceEquals(steuerung, verbunden))
                return;

            if (verbunden != null)
                WeakEventManager<Aufdecksteuerung, EventArgs>.RemoveHandler(verbunden, nameof(Aufdecksteuerung.Geaendert), SteuerungGeaendert);

            verbunden = steuerung;

            if (verbunden != null)
                WeakEventManager<Aufdecksteuerung, EventArgs>.AddHandler(verbunden, nameof(Aufdecksteuerung.Geaendert), SteuerungGeaendert);
        }

        private void SteuerungGeaendert(object? sender, EventArgs e) => Zeichne();

        /// <summary>
        /// Wie viele Aufdeckschritte <b>bis einschließlich diesem</b> gezeigt sind. Start- und Fragebildschirm zählen nicht mit, der
        /// Abschluss bleibt bei der vollen Zahl. Bis 2026-09-07 stand hier nur die Zahl davor: der erste Schritt deckte nichts auf.
        /// </summary>
        private int GezeigteSchritte()
        {
            if (Kontext?.Step is not { } schritt)
                return 0;

            var zaehltMit = !schritt.IsStart && !schritt.IsFinish && !schritt.IsQuestionOnly;

            return Kontext.PreviousStepsCount + (zaehltMit ? 1 : 0);
        }

        // --- Der Klick der Spielleitung ---

        /// <summary>Nur im großen Bild der Spielleitung, nie am Beamer und nicht in „Als Nächstes".</summary>
        private bool KlickWirkt => FuerLeitung && verbunden is { Bedienbar: true }
            && Kontext is { Question: RevealQuestion { Mode: RevealMode.Areas or RevealMode.Zoom or RevealMode.Spotlight } } kontext
            && ReferenceEquals(kontext.Step, kontext.Owner.CurrentStep);

        private void Bildplatz_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => Klick(e);

        /// <summary>Den Lichtkegel führt man mit gedrückter Taste über das Bild. Beim Ausschnitt nicht: dort wandert das Bild unter dem Zeiger weg.</summary>
        private void Bildplatz_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && Kontext?.Question is RevealQuestion { Mode: RevealMode.Spotlight })
                Klick(e);
        }

        private void Klick(MouseEventArgs e)
        {
            if (KlickWirkt && bild.StelleBei(e.GetPosition(bild)) is { } stelle)
                verbunden!.KlickAuf(stelle.X, stelle.Y);
        }

        // --- Meldung für die Spielleitung ---

        /// <summary>Die Spielleitung soll sehen, wo sie steht - die Mitspieler nicht.</summary>
        private void Melde(string text)
        {
            if (FuerLeitung)
                Hinweis.Text = text;
        }

        private void Melde(RevealQuestion frage, Aufdeckzustand z, int gezeigt)
        {
            if (z.Ausgeblendet)
            {
                Melde("Bild ausgeblendet");
                return;
            }

            if (frage.Mode == RevealMode.Areas)
            {
                // Gezaehlt werden SCHRITTE, nicht Flaechen - mehrere duerfen zusammen fallen.
                var schritte = RevealAreas.Schrittzahl(RevealAreas.Parse(frage.AreasJson));

                Melde($"{Math.Min(gezeigt, schritte)} von {schritte} Aufdeckschritten gezeigt");
                return;
            }

            Melde(z.Anteil <= 0
                ? frage.Mode is RevealMode.Zoom or RevealMode.Spotlight ? "Ganzes Bild zu sehen" : "Bild scharf"
                : Beschreibung(z));
        }

        /// <summary>Wie stark das Bild gerade verschleiert ist, in Worten - auch für die Schrittliste im Editor.</summary>
        internal static string Beschreibung(Aufdeckzustand z) => z.Mode switch
        {
            RevealMode.Pixelate => $"Raster {z.Staerke * z.Anteil:0}",
            RevealMode.Blur => $"Unschärfe {z.Staerke * z.Anteil:0}",
            RevealMode.Zoom => $"{1 / RevealProgress.Viewport(z.Optionen.ZoomFactor, z.Anteil, 0.5, 0.5).Size:0.#}-fach vergrößert",
            _ => $"Lichtkegel zu {100 * (1 - z.Anteil):0} % geöffnet",
        };

        // --- Laden ---

        /// <summary>
        /// Lädt das Bild. Was fehlt, erfährt <b>nur die Spielleitung</b>: der Beamer benutzt dieselbe Ansicht, und bis 2026-09-07
        /// stand der Satz mitten im Bild vor den Gästen.
        /// </summary>
        private bool LadeBild(RevealQuestion frage)
        {
            if (string.IsNullOrWhiteSpace(frage.ImageFileName))
                return Fehlt("Für diese Aufdeckfrage ist noch kein Bild hinterlegt.");

            var pfad = Path.Combine(Settings.ResourceRootFolder, frage.ImageFileName);

            // Gezeichnet wird bei laufender Automatik zehnmal in der Sekunde - gelesen nur einmal.
            if (geladen == pfad && bild.Quelle != null)
                return true;

            if (!File.Exists(pfad))
                return Fehlt("Das Bild dieser Frage liegt nicht im Datenordner.");

            // Die Datei kann da sein und trotzdem unlesbar - etwa eine .webp ohne deren Codec.
            if (Bildlader.Lade(pfad) is not { } neu)
                return Fehlt("Das Bild dieser Frage lässt sich nicht anzeigen.");

            geladen = pfad;
            bild.Quelle = neu;

            return true;
        }

        private bool Fehlt(string text)
        {
            geladen = null;
            bild.Quelle = null;
            Melde(text);

            return false;
        }
    }
}
