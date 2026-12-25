using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using System.Windows;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Der Dialog „Spiel duplizieren".</summary>
    public partial class DuplicateGameView : WindowBase
    {
        public DuplicateGameView()
        {
            InitializeComponent();
            Loaded += (_, _) =>
            {
                NameFeld.Focus();
                NameFeld.SelectAll();
            };
        }

        /// <summary>Fragt, was mitkommt. Liefert das neue Spiel oder <c>null</c>.</summary>
        public static Game? Ask(Game vorlage, Window? owner)
        {
            var vm = new DuplicateGameViewModel(vorlage);
            new DuplicateGameView { Owner = owner, DataContext = vm }.ShowDialog();
            return vm.Angelegt;
        }
    }
}
