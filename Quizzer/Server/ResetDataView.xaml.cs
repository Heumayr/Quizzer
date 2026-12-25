using Quizzer.Base;
using System.Windows;

namespace Quizzer.Server
{
    public partial class ResetDataView : WindowBase
    {
        public ResetDataView()
        {
            InitializeComponent();
        }

        // Ein PasswordBox laesst sich nicht binden; das Kennwort geht nur ins ViewModel.
        private void Kennwort_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is ResetDataViewModel vm)
                vm.Password = Kennwort.Password;
        }

        private void Abbrechen_Click(object sender, RoutedEventArgs e) => Close();
    }
}
