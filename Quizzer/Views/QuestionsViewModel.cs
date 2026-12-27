using Newtonsoft.Json;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.Fragenkatalog;
using Quizzer.Views.QuestionTypes;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Data;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views
{
    internal partial class QuestionsViewModel : ViewModelBase
    {
        private readonly Verwaltungsliste<QuestionBase> liste = new(nameof(QuestionBase.Designation));

        public ObservableCollection<QuestionBase> Questions => liste.Eintraege;

        public ICollectionView QuestionsView => liste.Ansicht;

        /// <summary>Suche und Filter über der Liste.</summary>
        public FragenfilterViewModel Filter { get; } = new();

        private SammelaenderungViewModel? sammelaenderung;

        /// <summary>Mehrere ausgewählte Fragen auf einmal ändern.</summary>
        public SammelaenderungViewModel Sammelaenderung
            => sammelaenderung ??= new SammelaenderungViewModel(() => SelectedQuestions, OnloadAsync);

        public QuestionsViewModel() => Filter.Geaendert += WendeFilter;

        private void WendeFilter() => QuestionsView.Filter = o => o is QuestionBase frage && Filter.Filter.Passt(frage);

        public override async Task VMSaveAsync()
        {
            using var ctrl = new QuestionBasesController();

            foreach (var q in Questions)
            {
                await ctrl.UpsertAsync(q);
            }

            await ctrl.SaveChangesAsync();
        }

        private AsyncRelayCommand? saveCommand;
        public ICommand SaveCommand => saveCommand ??= new AsyncRelayCommand(SaveCommandAsync);

        private async Task SaveCommandAsync(object? param)
        {
            await VMSaveAsync();
        }

        protected override async Task OnloadAsync()
        {
            using var ctrl = new QuestionBasesController();
            var questions = await ctrl.GetAllAsync();

            // V5: wie jede Frage bisher gelaufen ist - eine Abfrage für alle.
            using (var ctrlErgebnisse = new QuestionResultsController())
            {
                var statistik = await ctrlErgebnisse.StatistikJeFrageAsync();

                foreach (var frage in questions)
                    frage.Statistik = statistik.GetValueOrDefault(frage.Id, DataModels.Anzeige.FragenStatistik.Nie);
            }

            Uebernimm(QuestionOwnership.VisibleTo(questions));
        }

        /// <summary>Zeigt diese Fragen in der Liste.</summary>
        internal void Uebernimm(IEnumerable<QuestionBase> fragen)
        {
            liste.Zeige(fragen);
            Filter.SetzeFragen(Questions);
        }

        public ObservableCollection<QuestionBase> SelectedQuestions => liste.Auswahl;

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

        private Task AddQuestionAsync(object? commandParameter)
        {
            var question = AskForNewQuestion();

            return question == null ? Task.CompletedTask : EditQuestionAsync(question);
        }

        /// <summary>
        /// Eine neue Frage mit dem Stand der zuletzt gespeicherten (E1, M31, 2026-10-23). Der Typ
        /// wird seitdem im Editor gewählt - das eigene Fenster davor fällt weg. Nie <c>null</c>;
        /// die Rückgabe bleibt nullbar, damit die Aufrufer unverändert bleiben.
        /// </summary>
        private static QuestionBase? AskForNewQuestion() => QuestionTypes.Vorbelegung.NeueFrage();


        private async Task EditQuestionAsync(QuestionBase questionBase)
        {
            var window = new EditQuestionsView();

            if (window.DataContext is EditQuestionViewModel vm)
            {
                await vm.SetModel(questionBase);
                window.ShowDialog();

                await OnloadAsync();
            }
            else
            {
                throw new InvalidOperationException("DataContext is not of type EditQuestionViewModel");
            }
        }

        /// <summary>Viele Fragen auf einmal prüfen lassen (M81): die Auswahl, ohne Auswahl alles, was der Filter zeigt.</summary>
        public Visibility KiPruefenVisibility => Server.KiZugang.Moeglich ? Visibility.Visible : Visibility.Collapsed;

        public ICommand KiPruefenCommand => field ??= new AsyncRelayCommand(_ => KiPruefenAsync(), _ => !QuestionsView.IsEmpty);

        internal IReadOnlyCollection<QuestionBase> ZuPruefen => SelectedQuestions.Count > 0 ? [.. SelectedQuestions] : [.. QuestionsView.Cast<QuestionBase>()];

        private async Task KiPruefenAsync()
        {
            new KiFragenpruefungView
            {
                DataContext = new KiFragenpruefungViewModel(ZuPruefen, EditQuestionAsync),
                Owner = Window,
            }.ShowDialog();

            await OnloadAsync();
        }

        private AsyncRelayCommand? removeQuestionCommand;
        public ICommand RemoveQuestionCommand => removeQuestionCommand ??= new AsyncRelayCommand(RemoveQuestionAsync, _ => SelectedQuestions.Count > 0);

        /// <summary>
        /// Entfernt die ausgewählten Fragen - nach Rückfrage, und nicht, wenn sie in einem
        /// Spielfeld liegen.
        /// <para>
        /// Bis 2026-09-06 löschte dieser Weg <b>ohne jede Rückfrage</b>. Zwei Folgen hingen
        /// daran: <c>QuestionResult.QuestionBaseId</c> steht auf CASCADE, mit der Frage
        /// verschwand also ihre gesamte Spielhistorie; und liegt die Frage in einem Raster,
        /// scheitert das Löschen am NO ACTION von <c>GameGridCoordinate</c> - der Spielleiter
        /// bekam einen rohen Datenbankfehler zu sehen.
        /// </para>
        /// </summary>
        private async Task RemoveQuestionAsync(object? commandParameter)
        {
            if (SelectedQuestions == null || SelectedQuestions.Count == 0)
            {
                return;
            }

            var toRemove = new List<QuestionBase>(SelectedQuestions);

            if (!await ConfirmRemovalAsync(toRemove))
                return;

            using var ctrl = new QuestionBasesController();

            foreach (var question in toRemove)
            {
                await ctrl.DeleteAsync(question.Id);
            }

            await ctrl.SaveChangesAsync();
            await OnloadAsync();
        }

        /// <summary>
        /// Prüft, ob die Fragen überhaupt löschbar sind, und fragt sonst nach - mit dem, was
        /// dabei verloren geht.
        /// </summary>
        private static async Task<bool> ConfirmRemovalAsync(List<QuestionBase> toRemove)
        {
            using var ctrlZellen = new GameGridCoordinatesController();

            var spiele = await ctrlZellen.GameNamesUsingQuestionsAsync(toRemove.Select(q => q.Id));

            var belegt = toRemove
                .Where(q => spiele.ContainsKey(q.Id))
                .Select(q => $"{q.Designation} - liegt in: {string.Join(", ", spiele[q.Id])}")
                .ToList();

            if (belegt.Count > 0)
            {
                UserPrompt.Inform(
                    "Diese Fragen liegen in einem Spielfeld und lassen sich nicht löschen:"
                    + Environment.NewLine + Environment.NewLine
                    + string.Join(Environment.NewLine, belegt)
                    + Environment.NewLine + Environment.NewLine
                    + "Zuerst im Spielaufbau die Zuweisung entfernen.",
                    "Frage entfernen");

                return false;
            }

            using var ctrlErgebnisse = new QuestionResultsController();

            var ergebnisse = await ctrlErgebnisse.CountResultsOfQuestionsAsync(toRemove.Select(q => q.Id));

            var namen = string.Join(", ", toRemove.Select(q => q.Designation));
            var zeilen = ergebnisse == 1 ? "1 Ergebniszeile" : $"{ergebnisse} Ergebniszeilen";

            var frageText = ergebnisse == 0
                ? $"{namen} entfernen?"
                : $"{namen} entfernen?" + Environment.NewLine + Environment.NewLine
                  + $"Dabei werden {zeilen} aus gespielten Runden mitgelöscht. Das lässt sich "
                  + "nicht rückgängig machen.";

            return UserPrompt.Confirm(frageText, "Frage entfernen");
        }
    }
}