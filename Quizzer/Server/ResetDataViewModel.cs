using Quizzer.Base;
using Quizzer.Client;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Logic.Controller.TypedControllers;
using System.Windows.Input;

namespace Quizzer.Server
{
    /// <summary>
    /// Den Server auf den Auslieferungsstand zuruecksetzen (M64). Kennwort und Code prueft der Server; hier kommt davor
    /// die Rueckfrage mit den Zahlen, danach das Abholen des leeren Stands in die Zwischendatenbank.
    /// </summary>
    public sealed class ResetDataViewModel : ViewModelBase
    {
        internal const string Caption = "Alle Daten löschen";

        private string message = string.Empty;
        private string code = string.Empty;

        public string Password { get; set; } = string.Empty;

        public string Code
        {
            get => code;
            set { code = value; OnPropertyChanged(); }
        }

        public bool RemoveOtherAccounts { get; set; }

        public string Message
        {
            get => message;
            private set { message = value; OnPropertyChanged(); }
        }

        /// <summary>Nur fuer Tests: statt des Abholens ueber die Serversitzung.</summary>
        internal Func<Task>? ReloadForTests { get; set; }

        protected override Task OnloadAsync() => Task.CompletedTask;

        public override Task VMSaveAsync() => Task.CompletedTask;

        private AsyncRelayCommand? resetCommand;

        public ICommand ResetCommand => resetCommand ??= new AsyncRelayCommand(_ => ResetAsync());

        internal async Task ResetAsync()
        {
            if (ServerSession.Api is not { } api)
                return;

            if (Password.Length == 0 || string.IsNullOrWhiteSpace(Code))
            {
                Message = "Bitte Kennwort und Code eingeben.";
                return;
            }

            if (!UserPrompt.Confirm(await QuestionAsync(), Caption))
                return;

            ResetDataResponse result;
            try
            {
                result = await api.ResetDataAsync(Password, Code, RemoveOtherAccounts);
            }
            catch (Exception ex) when (ex is ApiException or ServerUnreachableException)
            {
                // Ein Code gilt nur einmal - fuer den naechsten Versuch braucht es einen neuen.
                Code = string.Empty;
                Message = ex.Message;
                return;
            }

            UserPrompt.Inform(await ReloadAsync(result), Caption);
            Window?.Close();
        }

        private async Task<string> QuestionAsync()
        {
            using var games = new GamesController();
            using var questions = new QuestionBasesController(games);

            var gameCount = (await games.GetAllAsync()).Count();
            var questionCount = (await questions.GetAllAsync()).Count();

            return $"Wirklich alles am Server löschen? Das betrifft {gameCount} Spiele und {questionCount} Fragen, dazu alle Punktestände, "
                + "Kategorien, Designs, Medien, Einreichungen und Mitspieler ohne Konto."
                + Environment.NewLine + Environment.NewLine
                + (RemoveOtherAccounts
                    ? "Auch alle anderen Konten werden gelöscht, nur deines bleibt."
                    : "Die Konten bleiben, auch die der anderen.")
                + Environment.NewLine + Environment.NewLine
                + "Das lässt sich nicht rückgängig machen. Zurück geht es nur mit einer Sicherung des Servers.";
        }

        /// <summary>Geloescht ist zu diesem Zeitpunkt schon - ein Fehler beim Abholen darf das nicht verschweigen.</summary>
        private async Task<string> ReloadAsync(ResetDataResponse result)
        {
            var done = $"Der Server ist zurückgesetzt. Gelöscht: {result.Games} Spiele, {result.Questions} Fragen, {result.Players} Mitspieler, "
                + $"{result.Accounts} Konten, {result.MediaFiles} Mediendateien.";

            try
            {
                if (ReloadForTests is { } reload)
                    await reload();
                else if (ServerSession.Sync is { } sync)
                    await sync.PullAsync();

                ServerSession.Background?.Refresh();
                return done;
            }
            catch (Exception ex) when (ex is ApiException or ServerUnreachableException or SyncSafetyException)
            {
                return done + Environment.NewLine + Environment.NewLine
                    + "Auf diesem Rechner stehen die alten Daten noch. Bitte „Vom Server neu laden“ wählen. (" + ex.Message + ")";
            }
        }
    }
}
