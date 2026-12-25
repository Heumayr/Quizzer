using Quizzer.Base;
using Quizzer.Client;
using System.Windows.Input;

namespace Quizzer.Server.Einreichungen
{
    /// <summary>Der Knopf „Einreichungen" im Startfenster samt der Zahl wartender Fragen (M51, Nr. 14).</summary>
    public sealed class EinreichungenKnopf : UcViewModelBase
    {
        private int offen;

        public string Text => offen > 0 ? $"Einreichungen ({offen})" : "Einreichungen";

        private AsyncRelayCommand? oeffnenCommand;

        public ICommand OeffnenCommand => oeffnenCommand ??= new AsyncRelayCommand(async _ =>
        {
            new EinreichungenView().ShowDialog();
            await LadeAsync();
        }, _ => !ServerSession.IsOffline);

        /// <summary>Holt die Zahl. Scheitert es, bleibt der Knopf ohne Zahl - das Fenster meldet den Grund.</summary>
        internal async Task LadeAsync()
        {
            offen = 0;

            if (ServerSession.IsActive && !ServerSession.IsOffline && ServerSession.Api is { } api)
            {
                try
                {
                    offen = (await api.GetEinreichungenAsync()).Einreichungen.Count;
                }
                catch (Exception ex) when (ex is ApiException or ServerUnreachableException)
                {
                    // Auch ein älterer Server ohne diese Funktion landet hier (404).
                    offen = 0;
                }
            }

            OnPropertyChanged(nameof(Text));
        }
    }
}
