using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.Fragenkatalog;

namespace Quizzer.Views.HelperViewModels
{
    /// <summary>
    /// Anschluss von Suche und Filter an die Auswahl für eine Zelle: gefiltert wird in <see cref="FragenfilterViewModel"/>,
    /// welche Kategorie die Spalte hat, sagt <see cref="Spaltenkategorie"/>.
    /// </summary>
    public partial class QuestionSelectorViewModel
    {
        private List<QuestionBase> freie = [];
        private Guid? spaltenkategorie;
        private bool spalteGewaehlt;

        public FragenfilterViewModel Filter { get; } = new();

        public QuestionSelectorViewModel()
            => Filter.Geaendert += () =>
            {
                AvailableQuestions = freie.Where(Filter.Filter.Passt).ToList();
                OnPropertyChanged(nameof(Markierung));
            };

        /// <summary>
        /// Die markierte Zeile. Eine Markierung belegt die Zelle; <c>null</c> kommt auch, wenn der Filter die Zeile ausblendet,
        /// und nimmt deshalb nichts weg - das tut nur „Auswahl entfernen".
        /// </summary>
        public QuestionBase? Markierung
        {
            get => SelectedQuestion;
            set
            {
                if (value != null)
                    SelectedQuestion = value;
            }
        }

        /// <summary>Wählt beim Öffnen die Kategorie der Spalte vor. Nur einmal: danach gilt, was der Spielleiter eingestellt hat.</summary>
        private async Task WaehleSpalteAsync()
        {
            if (spalteGewaehlt || Game == null || Coordinate == null)
                return;

            spalteGewaehlt = true;

            using var ctrl = new CategoriesController();
            spaltenkategorie = Spaltenkategorie.Fuer(Game, Coordinate.X, AllQuestion, await ctrl.GetAllAsync());

            if (spaltenkategorie is { } id)
                Filter.WaehleKategorie(id);
        }
    }
}
