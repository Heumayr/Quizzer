using Quizzer.Base;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Der KI-Assistent des Spielaufbaus: Spiel prüfen, Anweisungen umsetzen (M81).</summary>
    public partial class KiAssistentView : WindowBase
    {
        public KiAssistentView()
        {
            InitializeComponent();
            UnsavedChangesGuard.Attach(this);
        }

        public static void ShowFor(ISpielaufbauFenster fenster)
            => new KiAssistentView { Owner = fenster.Window, DataContext = new KiAssistentViewModel(fenster) }.ShowDialog();
    }
}
