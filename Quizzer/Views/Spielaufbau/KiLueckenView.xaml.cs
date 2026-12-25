using Quizzer.Base;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Der Dialog „Lücken mit KI füllen".</summary>
    public partial class KiLueckenView : WindowBase
    {
        public KiLueckenView()
        {
            InitializeComponent();
            UnsavedChangesGuard.Attach(this);
        }

        public static void ShowFor(ISpielaufbauFenster fenster)
            => new KiLueckenView { Owner = fenster.Window, DataContext = new KiLueckenViewModel(fenster) }.ShowDialog();
    }
}
