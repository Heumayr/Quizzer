using Quizzer.Base;

namespace Quizzer.Views.Fragenkatalog
{
    public partial class SammelaenderungView : WindowBase
    {
        public SammelaenderungView()
        {
            InitializeComponent();

            DataContextChanged += (_, _) => (DataContext as SammelaenderungViewModel)?.Schliesse = Close;
        }
    }
}
