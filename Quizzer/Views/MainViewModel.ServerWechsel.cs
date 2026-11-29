using Quizzer.Base;
using Quizzer.DataModels;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views
{
    /// <summary>Zum anderen eingetragenen Server wechseln, etwa Echt und Prüfstand (M42).</summary>
    public partial class MainViewModel
    {
        public string SwitchServerText => $"Zu „{UserSettings.OtherServerLabel(UserSettings.Load())}“ wechseln";

        public Visibility SwitchServerVisibility
            => Server.ServerSession.IsActive && UserSettings.OtherServerLabel(UserSettings.Load()).Length > 0
                ? Visibility.Visible : Visibility.Collapsed;

        private AsyncRelayCommand? switchServerCommand;

        /// <summary>
        /// Wie Abmelden, aber <b>ohne</b> abzumelden: Offenes geht vorher zum Server, dann Neustart am
        /// anderen. Der Schlüssel dieses Servers bleibt - mit „Anmeldung merken" geht es zurück ohne Kennwort.
        /// </summary>
        public ICommand SwitchServerCommand => switchServerCommand ??= new AsyncRelayCommand(async _ =>
        {
            var ziel = UserSettings.OtherServerLabel(UserSettings.Load());
            var offen = await Server.ServerSession.FlushAsync();

            var frage = $"Zu „{ziel}“ wechseln und neu starten? Offene Fenster werden dabei geschlossen.";
            if (offen > 0)
            {
                frage += Environment.NewLine + Environment.NewLine
                    + $"{offen} Änderung(en) sind noch nicht beim Server. Sie bleiben auf diesem Rechner und gehen "
                    + "hinaus, sobald du wieder hierher wechselst.";
            }

            if (!UserPrompt.Confirm(frage, "Server wechseln") || !UserSettings.SwitchServer())
                return;

            AppRestart.Restart();
        }, _ => Server.ServerSession.IsActive);
    }
}
