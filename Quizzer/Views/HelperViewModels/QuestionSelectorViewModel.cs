using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Extentions;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.QuestionTypes;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Data;
using Quizzer.DataModels.Helpers;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.HelperViewModels
{
    public partial class QuestionSelectorViewModel : ViewModelBase
    {
        public Game? Game { get; set; }

        public QuestionBase[] AllQuestion { get; set; } = [];

        public GameGridCoordinate? Coordinate { get; set; }

        public QuestionBase? SelectedQuestion
        {
            get => Coordinate?.QuestionBase;
            set
            {
                Coordinate?.QuestionBase = value;

                // Bewusst (Guid?)null und nicht default: der Ausdruck haette sonst den Typ Guid,
                // und "keine Frage" waere Guid.Empty. Der Aufrufer prueft aber auf HasValue -
                // nach einem "Auswahl entfernen" sprang er deshalb an seinem Nachladezweig
                // vorbei, und die geleerte Zelle zeigte weiter ihre alten Punkte.
                Coordinate?.QuestionBaseId = value != null ? value.Id : (Guid?)null;

                OnPropertyChanged(nameof(SelectedQuestion));
                OnPropertyChanged(nameof(Markierung));
                OnPropertyChanged(nameof(CurrentSelectedQuestionDisplay));
                SonderregelGeaendert();
                TeamartGeaendert();
            }
        }

        protected override async Task OnloadAsync()
        {
            using var qCtrl = new QuestionBasesController();

            // Derselbe Filter wie in der Fragenliste: was der angemeldete Spielleiter nicht
            // sieht, darf er auch nicht auf eine Zelle legen.
            var sichtbar = QuestionOwnership.VisibleTo(await qCtrl.GetAllAsync());

            using (var ctrlErgebnisse = new QuestionResultsController(qCtrl))
            {
                var statistik = await ctrlErgebnisse.StatistikJeFrageAsync();

                foreach (var frage in sichtbar)
                    frage.Statistik = statistik.GetValueOrDefault(frage.Id, DataModels.Anzeige.FragenStatistik.Nie);
            }

            AllQuestion = sichtbar.ToArray();
            CalculateAvailableQuestions();
            await WaehleSpalteAsync();
        }

        /// <summary>
        /// Was in der Maske neben „Ausgewählt" steht.
        /// <para>
        /// <b>Deutsch seit 2026-09-07</b> - hier stand „No question selected", und zwar sichtbar
        /// in einer sonst durchgehend deutschen Maske (<c>QuestionSelectorView.xaml</c>, Label
        /// neben der Auswahl).
        /// </para>
        /// </summary>
        public string CurrentSelectedQuestionDisplay => Coordinate?.QuestionBase != null
            ? $"{Coordinate.QuestionBase.Category?.Designation} {Coordinate.QuestionBase.Designation} {Coordinate.QuestionBase.Difficulty.DescriptionOrString()} {Coordinate.QuestionBase.Points}"
            : "Keine Frage ausgewählt";

        public void SetDependencys(Game game, GameGridCoordinate coordinate)
        {
            Game = game;
            Coordinate = coordinate;
            OnModelChanged();
            CalculateAvailableQuestions();
        }

        public void OnModelChanged()
        {
            OnPropertyChanged(nameof(AvailableQuestions));
            OnPropertyChanged(nameof(Game));
            OnPropertyChanged(nameof(Coordinate));
            OnPropertyChanged(nameof(SelectedQuestion));
            OnPropertyChanged(nameof(CurrentSelectedQuestionDisplay));
            SonderregelGeaendert();
            TeamartGeaendert();
        }

        public override async Task VMSaveAsync()
        {
            if (Coordinate == null) return;

            // Hinweis: diese Methode hat heute keinen Aufrufer - der Auswahldialog wird ueber
            // ShowDialog geoeffnet und geschlossen, ohne dass jemand VMSaveAsync ruft.
            // Geschrieben wird die Zelle in EditGameViewModel.SaveCoordinateAsync. Die Punkte
            // werden hier trotzdem gerechnet, damit die Methode richtig bleibt, falls sie je
            // wieder angeschlossen wird.
            if (Game != null)
                Coordinate.Game = Game;

            Coordinate.CalculateAndSetCurrentPoints();

            using var ctrlCoords = new GameGridCoordinatesController();
            await ctrlCoords.UpsertAsync(Coordinate);
            await ctrlCoords.SaveChangesAsync();
        }

        public List<QuestionBase> AvailableQuestions
        {
            get => availableQuestions;
            set
            {
                availableQuestions = value;
                OnPropertyChanged();
            }
        }

        public void CalculateAvailableQuestions()
        {
            var used = Game?.GameGridCoordinates
                .Where(c => c.QuestionBaseId != null && c.QuestionBaseId.Value != Guid.Empty)
                .Select(c => c.QuestionBaseId!.Value)
                .ToHashSet() ?? new HashSet<Guid>();

            var choices = AllQuestion
                .Where(q => q.Id != Guid.Empty && !used.Contains(q.Id) && PasstZumSpiel(q))
                .OrderBy(q => q.Designation, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            //if (SelectedQuestion != null && !choices.Contains(SelectedQuestion))
            //{
            //    choices.Prepend(SelectedQuestion);
            //}
            freie = choices;
            Filter.SetzeFragen(freie);
        }

        private AsyncRelayCommand? openQuestionCommand;
        public ICommand OpenQuestionCommand => openQuestionCommand ??= new AsyncRelayCommand(OpenQuestionAsync);

        private async Task OpenQuestionAsync(object? model)
        {
            if (model is QuestionBase questionBase)
            {
                await EditQuestionAsync(questionBase);
            }
        }

        private AsyncRelayCommand? addQuestionCommand;
        public ICommand AddQuestionCommand => addQuestionCommand ??= new AsyncRelayCommand(AddQuestionAsync);

        /// <summary>
        /// Legt eine neue Frage an - und legt sie danach auf die Kachel.
        /// <para>
        /// <b>Nutzerwunsch vom 2026-09-06:</b> „wenn man ein spiel editiert sollte man wenn man
        /// eine kachel wählt dort nicht nur bestehende fragen auswählen können sonder ggf. auch
        /// neue anlegen über den fragen editor".
        /// </para>
        /// <para>
        /// <b>Den Knopf gab es schon</b> - was fehlte, war der letzte Schritt: die neu angelegte
        /// Frage landete in der Liste, und man musste sie dort noch einmal suchen und anklicken.
        /// Wer aus einer Kachel heraus anlegt, meint diese Kachel.
        /// </para>
        /// </summary>
        private async Task AddQuestionAsync(object? commandParameter)
        {
            var question = AskForNewQuestion();
            question?.CategoryId = spaltenkategorie ?? question.CategoryId;

            if (question == null)
                return;

            // Die gespeicherte Frage kann eine andere sein als die übergebene: ein KI-Entwurf
            // ersetzt sie im Editor (M31).
            var gespeichert = await EditQuestionAsync(question, eineFrage: true);

            if (gespeichert == null || gespeichert.Id == Guid.Empty)
                return;

            SelectedQuestion = gespeichert;

            Window?.Close();
        }

        /// <summary>
        /// Eine neue Frage mit dem Stand der zuletzt gespeicherten (E1, M31, 2026-10-23). Der Typ
        /// wird seitdem im Editor gewählt - das eigene Fenster davor fällt weg. Nie <c>null</c>;
        /// die Rückgabe bleibt nullbar, damit die Aufrufer unverändert bleiben.
        /// </summary>
        private static QuestionBase? AskForNewQuestion() => QuestionTypes.Vorbelegung.NeueFrage();


        /// <summary>
        /// Öffnet den Frageneditor. Liefert die gespeicherte Frage - oder <c>null</c>, denn ein
        /// Abbruch darf nichts auf die Kachel legen.
        /// </summary>
        private async Task<QuestionBase?> EditQuestionAsync(QuestionBase questionBase, bool eineFrage = false)
        {
            var window = new EditQuestionsView();

            if (window.DataContext is not EditQuestionViewModel vm)
                throw new InvalidOperationException("DataContext is not of type EditQuestionViewModel");

            // Aus einer Kachel heraus ist genau eine Frage gemeint - kein „Speichern und nächste".
            vm.EineFrage = eineFrage;

            await vm.SetModel(questionBase);
            window.ShowDialog();

            await OnloadAsync();

            return vm.ResultState is EditResultState.New or EditResultState.Updated ? vm.Question : null;
        }

        private RelayCommand? closeCommand;
        public ICommand CloseCommand => closeCommand ??= new RelayCommand(Close);

        private void Close(object? commandParameter)
        {
            Window?.Close();
        }

        private AsyncRelayCommand? editSelectedQuestionCommand;
        public ICommand EditSelectedQuestionCommand => editSelectedQuestionCommand ??= new AsyncRelayCommand(EditSelectedQuestion);

        private Task EditSelectedQuestion(object? commandParameter)
        {
            if (SelectedQuestion is null)
            {
                return Task.CompletedTask;
            }

            return EditQuestionAsync(SelectedQuestion);
        }

        private RelayCommand? deselectCommand;
        public ICommand DeselectCommand => deselectCommand ??= new RelayCommand(Deselect);

        private void Deselect(object? commandParameter)
        {
            SelectedQuestion = null;
            CalculateAvailableQuestions();
        }

        private AsyncRelayCommand? selectAndCloseCommand;
        private List<QuestionBase> availableQuestions = new();

        public ICommand SelectAndCloseCommand => selectAndCloseCommand ??= new AsyncRelayCommand(SelectAndCloseAsync);

        private async Task SelectAndCloseAsync(object? commandParameter)
        {
            if (commandParameter is QuestionBase questionBase)
            {
                if (SelectedQuestion?.Id != questionBase.Id)
                {
                    SelectedQuestion = questionBase;
                }

                Window?.Close();
            }
        }
    }
}