using Quizzer.Base;
using System.Windows;

namespace Quizzer.Server
{
    public partial class TwoFactorView : WindowBase
    {
        public TwoFactorView()
        {
            InitializeComponent();
        }

        /// <summary>Nicht <c>Activated</c>: so heisst schon das Ereignis des Fensters, und der Name verdeckte es (AP6).</summary>
        public bool TwoFactorActivated => (DataContext as TwoFactorViewModel)?.Activated == true;

        // Ein PasswordBox laesst sich nicht binden; das Kennwort geht nur ins ViewModel.
        private void Kennwort_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is TwoFactorViewModel vm)
                vm.Password = Kennwort.Password;
        }
    }
}
