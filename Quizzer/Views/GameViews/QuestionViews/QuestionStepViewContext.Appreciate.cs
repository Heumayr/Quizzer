using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using System.Windows;

namespace Quizzer.Views.GameViews.QuestionViews
{
    /// <summary>
    /// Eingabe-Teil der Schrittanzeige (Schaetzfrage, Freitext): was zu tun ist und - zum Schluss - was richtig
    /// gewesen waere.
    /// </summary>
    public partial class QuestionStepViewContext
    {
        /// <summary>Die Frage als Schaetzfrage, sofern es eine ist.</summary>
        public AppreciateQestion? AppreciateQuestion => Question as AppreciateQestion;

        /// <summary>
        /// Die Lösung im Klartext. Wird erst am Abschlussschritt fuer alle sichtbar - vorher nur in der Spielleiteransicht,
        /// sonst stuende die Antwort auf dem Beamer. Leer, wo es keine in Worten gibt.
        /// </summary>
        public string AppreciateExpectedText => Eingabewertung.Loesung(Question);

        /// <summary>Was die Spieler am Telefon tun sollen, im Klartext.</summary>
        public string AppreciateAskText => Eingabewertung.Aufforderung(Question);

        /// <summary>
        /// Ob die Lösung angezeigt werden darf: in der Spielleiteransicht immer, auf dem Spielerbildschirm erst beim
        /// Abschlussschritt.
        /// </summary>
        public Visibility AppreciateExpectedVisibility
            => AppreciateExpectedText.Length > 0 && ZeigtLoesung ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Die Aufforderung - solange die Aufloesung noch aussteht.</summary>
        public Visibility AppreciateAskVisibility
            => AppreciateAskText.Length > 0 && !(Step?.IsFinish ?? false) ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>
        /// Meldet die abgeleiteten Werte als geaendert. Wird aus den Settern von Step und
        /// IsMasterView aufgerufen - beide entscheiden mit, ob der Sollwert gezeigt wird.
        /// </summary>
        private void RaiseAppreciateChanged()
        {
            OnPropertyChanged(nameof(AppreciateQuestion));
            OnPropertyChanged(nameof(AppreciateExpectedText));
            OnPropertyChanged(nameof(AppreciateAskText));
            OnPropertyChanged(nameof(AppreciateExpectedVisibility));
            OnPropertyChanged(nameof(AppreciateAskVisibility));
            OnPropertyChanged(nameof(TafelVisibility));
            OnPropertyChanged(nameof(LoesungstafelVisibility));
        }
    }
}
