using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using System.Windows;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Das Fenster „Spiel mit KI bauen".</summary>
    public partial class KiSpielView : WindowBase
    {
        public KiSpielView()
        {
            InitializeComponent();
            UnsavedChangesGuard.Attach(this);
            Loaded += (_, _) => ThemenFeld.Focus();
        }

        /// <summary>Zeigt das Fenster. Liefert das angelegte Spiel oder <c>null</c>.</summary>
        public static Game? Ask(Window? owner)
        {
            var window = new KiSpielView { Owner = owner };
            window.ShowDialog();
            return (window.DataContext as KiSpielViewModel)?.Angelegt;
        }
    }
}
