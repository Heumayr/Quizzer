using Quizzer.Base;
using Quizzer.DataModels;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Server
{
    /// <summary>
    /// Zwischen zwei Servern wechseln, etwa Echt und Prüfstand (M42). Der Knopf erscheint nur, wenn
    /// ein zweiter eingetragen ist - beim Freund also nie. Getauscht wird in den Einstellungen; die
    /// Sitzung je Server (Schlüssel, Zwischendatenbank) bleibt, wie sie ist.
    /// </summary>
    public sealed partial class ServerLoginViewModel
    {
        /// <summary>Der Name des aktiven Servers in Klammern, wenn er einen hat - „(Prüfstand)".</summary>
        public string ServerNameText
            => UserSettings.Load().ServerName is { Length: > 0 } name ? $"({name.Trim()})" : string.Empty;

        public string SwitchServerText => $"Zu „{UserSettings.OtherServerLabel(UserSettings.Load())}“ wechseln";

        public Visibility SwitchServerVisibility
            => string.IsNullOrEmpty(Busy) && UserSettings.OtherServerLabel(UserSettings.Load()).Length > 0
                ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Nach dem Tausch neu laden; Tests setzen eine Attrappe statt der Probe am Netz.</summary>
        internal Func<Task>? ReloadForTests { get; set; }

        private AsyncRelayCommand? switchServerCommand;

        public ICommand SwitchServerCommand => switchServerCommand ??= new AsyncRelayCommand(async _ =>
        {
            if (!UserSettings.SwitchServer())
                return;

            // Ein Code-Feld oder eine Meldung gehören zum anderen Server.
            codeRequired = false;
            Code = string.Empty;
            Password = string.Empty;
            Error = string.Empty;
            OnPropertyChanged(nameof(CodeVisibility));
            MeldeServerwahl();

            await (ReloadForTests ?? OnloadAsync)();
        });

        private void MeldeServerwahl()
        {
            OnPropertyChanged(nameof(ServerNameText));
            OnPropertyChanged(nameof(SwitchServerText));
            OnPropertyChanged(nameof(SwitchServerVisibility));
        }
    }
}
