using Quizzer.Base;

using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Quizzer.Views.QuestionTypes
{
    public partial class EditQuestionViewModel : ViewModelBase
    {
        public Array Difficulties { get; } = Enum.GetValues(typeof(Difficulty));

        public ObservableCollection<Category> Categories
        {
            get => categories;
            set
            {
                categories = value;
                OnPropertyChanged();
            }
        }

        public Category? SelectedCategory
        {
            get
            {
                return _question?.Category;
            }

            set
            {
                _question?.Category = value;

                if (value != null)
                {
                    _question?.CategoryId = value.Id;
                }

                OnPropertyChanged();
                Revalidate();
            }
        }

        protected override async Task OnloadAsync()
        {
            using var catCtrl = new CategoriesController();

            var categories = await catCtrl.GetAllAsync();

            Categories = new ObservableCollection<Category>(categories);

            await dubletten.LadeVergleichAsync();

            if (Question != null && Question.CategoryId != Guid.Empty)
                SelectedCategory = categories.FirstOrDefault(c => c.Id == Question.CategoryId);

            OnPropertyChanged(nameof(SelectedCategory));
            Revalidate();
        }

        private QuestionBase? _question;

        public QuestionBase? Question
        {
            get => _question;
            set
            {
                if (value == null)
                    throw new Exception("Can't set null model");

                _question = value;

                // Frueher stand hier ein Zugriff auf Categories - die Liste ist zu diesem
                // Zeitpunkt aber noch leer (SetModel laeuft vor OnloadAsync), und der Setter
                // von SelectedCategory hat dabei Question.Category auf null gesetzt.
                // Aufgeloest wird die Kategorie jetzt ausschliesslich in OnloadAsync.
                OnModelChanged();
                Revalidate();
            }
        }

        public void OnModelChanged()
        {
            OnPropertyChanged(nameof(SelectedCategory));
            OnPropertyChanged(nameof(Question));

            // Ohne das bleibt der Knopf "Aufdecken einrichten" verborgen: die Sichtbarkeit wird
            // aufgeloest, solange Question noch null ist, und danach meldet niemand mehr.
            Aufdecken.MeldeRevealGeaendert();

            BaueZeileneditor();
            MeldeGrunddaten();
        }

        public async Task SetModel(QuestionBase questionBase)
        {
            ResultState = EditResultState.Canceled;
            await LoadModel(questionBase);
        }

        internal async Task LoadModel(QuestionBase questionBase)
        {
            if (questionBase.Id == Guid.Empty)
            {
                Question = questionBase;
                Aenderung.MarkSaved();
                return;
            }

            using var ctrl = new QuestionBasesController();
            var q = await ctrl.GetAsync(questionBase.Id);

            if (q == null)
                throw new Exception("Model could not be loaded");

            Question = q;
            Aenderung.MarkSaved();
        }

        private AsyncRelayCommand? saveCommand;

        public ICommand SaveCommand => saveCommand ??= new AsyncRelayCommand(SaveAsync, _ => CanSave);

        private async Task SaveAsync(object? commandParameter)
        {
            if (Question == null) return;

            await VMSaveAsync();

            // Abgewiesen: neu geladen wuerfe weg, was gerade in der Maske steht.
            if (!CanSave)
                return;

            await LoadModel(Question);
            Revalidate();
        }

        public override async Task VMSaveAsync()
        {
            if (Question == null) return;

            // Was in der Typmaske steht, geht erst hier in die Frage. Liefe das bei jedem
            // Tastendruck, verschwaende eine Zeile unter dem Cursor, sobald man ihren Text
            // loescht - der Uebersetzer raeumt leere Zeilen weg.
            UebernimmZeilen();

            // Das letzte Tor, und zwar HIER und nicht nur am Knopf: Bezeichnung, Punkte und
            // Fragetext binden unmittelbar ans Modell, das keine Aenderungen meldet. Ohne diese
            // Zeile liess sich eine Frage mit geleerter Bezeichnung speichern, und in der
            // Fragenliste stand danach eine namenlose Zeile.
            Revalidate();

            if (!CanSave)
                return;

            var wasNew = Question.Id == Guid.Empty;

            // Nur eine neue Frage bekommt einen Besitzer. Eine bestehende ohne Besitzer gehoert
            // allen - sie beim blossen Oeffnen zu vereinnahmen wuerde sie den anderen
            // Spielleitern wegnehmen.
            if (wasNew)
                DataModels.QuestionOwnership.ClaimIfUnowned(Question);

            using var ctrl = new QuestionBasesController();
            await ctrl.SaveWithStepsAsync(Question);
            await ctrl.SaveChangesAsync();
            ResultState = wasNew ? EditResultState.New : EditResultState.Updated;

            dubletten.Merke(Question);

            // E1: die nächste neue Frage beginnt mit Typ, Kategorie und Punkten dieser.
            if (wasNew)
                Vorbelegung.Merke(Question);
        }

        private AsyncRelayCommand? saveAndCloseCommand;
        public ICommand SaveAndCloseCommand => saveAndCloseCommand ??= new AsyncRelayCommand(SaveAndCloseAsync, _ => CanSave);

        private async Task SaveAndCloseAsync(object? param)
        {
            await SaveAsync(param);

            if (CanSave)
                Window?.Close();
        }

        private ObservableCollection<Category> categories = new();
    }
}