using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>Was die Antwortzeit vom Fragefenster braucht (AP11) - mehr sieht sie nicht.</summary>
    internal interface IAntwortzeitFenster
    {
        CountdownViewModel? Countdown { get; }

        Game? Spiel { get; }

        QuestionBase? Question { get; }

        /// <summary>Was gerade am Beamer steht.</summary>
        QuestionStepResource? CurrentStep { get; }

        /// <summary>Ob die Frage zu beantworten ist: nicht gespielt, keine Vorphase davor, keine Beratung mit eigener Uhr.</summary>
        bool FrageOffen { get; }

        void GibEingabenFrei();

        void SperreWegenZeit();
    }

    /// <summary>
    /// Der Countdown, der von selbst startet (M52): sobald die Frage am Beamer lesbar ist, und mit jedem neu gezeigten Schritt von
    /// vorn - ein neuer Hinweis ist eine neue Gelegenheit, und die Telefone wären sonst mitten in den Hinweisen zu. Er endet, wenn
    /// jemand buzzert oder alle abgegeben haben; eine zurückgesetzte Runde bekommt wieder die volle Zeit. Abgelaufen sperrt er die
    /// Telefone wie der Countdown von Hand.
    /// </summary>
    internal sealed class AntwortzeitSteuerung(IAntwortzeitFenster fenster)
    {
        private readonly HashSet<QuestionStepResource> gezeigt = [];
        private bool laeuft;
        private bool beantwortet;

        private bool IstLesbar => fenster.CurrentStep is { IsStart: false, IsFinish: false };

        /// <summary>Am Beamer steht ein anderer Schritt. Zurückblättern startet nichts, die Auflösung beendet die Zeit.</summary>
        internal void SchrittGewechselt()
        {
            if (fenster.CurrentStep is { IsFinish: true })
                Beende();
            else if (IstLesbar && fenster.FrageOffen && gezeigt.Add(fenster.CurrentStep!) && !beantwortet)
                Starte();
        }

        /// <summary>Die Frage liegt auf den Telefonen - nach einer Vorphase steht sie womöglich schon am Beamer.</summary>
        internal void FrageAusgespielt() => SchrittGewechselt();

        /// <summary>„Runde zurücksetzen": alle dürfen wieder, mit voller Zeit.</summary>
        internal void NeueRunde()
        {
            beantwortet = false;

            if (IstLesbar && fenster.FrageOffen)
                Starte();
        }

        /// <summary>Jemand hat gebuzzert oder alle haben abgegeben.</summary>
        internal void Beantwortet()
        {
            beantwortet = true;
            Beende();
        }

        /// <summary>Die Spielleitung hat selbst einen Countdown gestartet - der gehört ihr, die Abgaben beenden ihn nicht.</summary>
        internal void VonHand() => laeuft = false;

        internal void Beende()
        {
            if (!laeuft)
                return;

            laeuft = false;
            fenster.Countdown?.Stoppe();
        }

        private void Starte()
        {
            var sekunden = Antwortzeit.Fuer(fenster.Spiel, fenster.Question);

            if (sekunden == 0 || fenster.Countdown is not { } countdown)
                return;

            laeuft = true;
            fenster.GibEingabenFrei();
            countdown.Starte(sekunden, () =>
            {
                laeuft = false;
                fenster.SperreWegenZeit();
            });
        }
    }
}
