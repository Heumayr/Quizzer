using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Schrittbau;

namespace Quizzer.Views.QuestionTypes.Typed
{
    /// <summary>
    /// „Top 10" und „Freitext für alle" (M54): eine Liste, je Zeile ein Begriff. Sie steht an der Frage, nicht in Schritten - so
    /// kann sie weder auf den Beamer noch auf ein Telefon geraten. Wie die Parameter der Minispiele schreibt sie sofort.
    /// </summary>
    public sealed class BegriffslisteViewModel : ZeileneditorViewModel
    {
        private readonly QuestionBase frage;

        internal BegriffslisteViewModel(IStepComposer composer, QuestionBase frage, Action melde) : base(composer, frage, melde)
            => this.frage = frage;

        private bool IstTop10 => frage is TopListQuestion;

        public override object? Zusatzmaske => this;

        public string Listentitel => IstTop10 ? "Die Liste – Platz 1 zuerst, je Zeile einer" : "Was als richtig gilt – je Zeile eine Antwort";

        public string Erklaerung => (IstTop10
                ? "Reihum nennt jeder einen Begriff. Kleine Tippfehler, Groß- und Kleinschreibung und Akzente sind egal. "
                : "Die erste Zeile steht am Ende als Lösung am Beamer. Kleine Tippfehler, Groß- und Kleinschreibung und Akzente sind egal. ")
            + "Weitere Schreibweisen in derselben Zeile mit | trennen, zum Beispiel: USA | Vereinigte Staaten.";

        public string Liste
        {
            get => frage switch
            {
                TopListQuestion top10 => top10.Entries,
                FreeTextQuestion freitext => freitext.AcceptedAnswers,
                _ => string.Empty,
            };
            set
            {
                if (frage is TopListQuestion top10)
                    top10.Entries = value;
                else if (frage is FreeTextQuestion freitext)
                    freitext.AcceptedAnswers = value;

                Geaendert();
            }
        }

        /// <summary>Was das Spiel daraus liest.</summary>
        public string Listenstand
        {
            get
            {
                var anzahl = Begriffsliste.Lies(Liste).Count;

                return IstTop10
                    ? $"{anzahl} {(anzahl == 1 ? "Platz" : "Plätze")} (mindestens {NeueTypenChecks.MinListe})."
                    : $"{anzahl} {(anzahl == 1 ? "Antwort" : "Antworten")}.";
            }
        }

        /// <summary>
        /// Übernimmt beim Typwechsel im Neu-Fenster, was als Liste taugt. <c>true</c>: die alten Zeilen sind verbraucht - sie
        /// stünden sonst als Hinweis am Beamer und verrieten die Lösung.
        /// </summary>
        internal bool Uebernimm(ZeileneditorViewModel von)
        {
            var zeilen = von.Zeilen.Where(z => !string.IsNullOrWhiteSpace(z.Text)).ToList();
            var richtige = zeilen.Where(z => z.IstRichtig).ToList();

            if (von is BegriffslisteViewModel alt)
                Liste = alt.Liste;
            else if (IstTop10 || richtige.Count > 0)
                Liste = string.Join(Environment.NewLine, (IstTop10 ? zeilen : richtige).Select(z => z.Text.Trim()));
            else
            {
                Liste = von.Abschluss?.Text.Trim() ?? string.Empty;
                return false;
            }

            return true;
        }

        protected override void Melde()
        {
            base.Melde();

            OnPropertyChanged(nameof(Liste));
            OnPropertyChanged(nameof(Listenstand));
        }
    }
}
