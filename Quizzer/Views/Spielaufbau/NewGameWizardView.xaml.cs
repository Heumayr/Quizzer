using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using System.Windows;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Der Assistent „Neues Spiel zusammenstellen".</summary>
    public partial class NewGameWizardView : WindowBase
    {
        public NewGameWizardView()
        {
            InitializeComponent();
            Loaded += (_, _) =>
            {
                NameFeld.Focus();
                NameFeld.SelectAll();
            };
        }

        /// <summary>Zeigt den Assistenten. Liefert das angelegte Spiel oder <c>null</c>.</summary>
        public static Game? Ask(Window? owner)
        {
            var window = new NewGameWizardView { Owner = owner };
            window.ShowDialog();
            return (window.DataContext as NewGameWizardViewModel)?.Angelegt;
        }
    }
}
