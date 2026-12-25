using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Spielaufbau;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>„Spiel duplizieren" (M51, Nummer 10): ein früherer Abend als Vorlage. Die Fragen werden dabei nicht verdoppelt.</summary>
    public sealed class DuplicateGameViewModel(Game vorlage) : ViewModelBase
    {
        public string Titel => $"„{vorlage.Designation.Trim()}“ duplizieren";

        public string Name { get; set; } = $"{vorlage.Designation.Trim()} (Kopie)";

        public bool MitFragen { get; set; } = true;

        public bool MitTeams { get; set; } = true;

        /// <summary>Das neue Spiel; <c>null</c> nach „Abbrechen".</summary>
        public Game? Angelegt { get; private set; }

        public ICommand CreateCommand => field ??= new AsyncRelayCommand(_ => CreateAsync(), _ => !string.IsNullOrWhiteSpace(Name));

        internal async Task CreateAsync()
        {
            Angelegt = await Spielanlage.DuplicateAsync(vorlage.Id, new Kopierauftrag(Name, MitFragen, MitTeams));
            Window?.Close();
        }

        public ICommand CancelCommand => field ??= new RelayCommand(_ => Window?.Close());

        protected override Task OnloadAsync() => Task.CompletedTask;

        public override Task VMSaveAsync() => Task.CompletedTask;
    }
}
