using Quizzer.Base;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Server;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Der KI-Assistent des Spielaufbaus (M81): das ganze Spiel prüfen und Anweisungen in eigenen Worten umsetzen. Beides teilt
    /// sich eine laufende Anfrage und eine Statuszeile.
    /// </summary>
    public sealed class KiAssistentViewModel : ViewModelBase, IHasUnsavedChanges
    {
        public KiAssistentViewModel(ISpielaufbauFenster fenster)
        {
            Umbau = new KiUmbau(fenster, Lauf);
            Pruefung = new KiSpielpruefung(fenster, Lauf, Umbau);
        }

        internal Func<CancellationToken, Task<KiStatusDto>> FrageStatus { get; set; } = KiZugang.StatusAsync;

        public KiLauf Lauf { get; } = new();

        public KiSpielpruefung Pruefung { get; }

        public KiUmbau Umbau { get; }

        internal async Task LoadAsync()
        {
            Lauf.Status = "Frage die KI …";

            try
            {
                var s = await FrageStatus(CancellationToken.None);
                Lauf.Status = s.Verfuegbar ? s.Beschreibung + KiZugang.Rest(s.VerbleibendHeute) : s.Grund;
            }
            catch (Exception e) when (KiZugang.IstMeldung(e))
            {
                Lauf.Status = e.Message;
            }
        }

        protected override Task OnloadAsync() => LoadAsync();

        public override Task VMSaveAsync() => Task.CompletedTask;

        public bool HasUnsavedChanges => Umbau.Zeilen.Any(z => z.Bereit);

        public string DiscardQuestion => "Die Vorschläge der KI sind noch nicht übernommen.\n\nVerwerfen?";

        public ICommand CloseCommand => field ??= new RelayCommand(_ => Window?.Close());

        /// <summary>Über das Fensterkreuz verlassen: die laufende Anfrage soll nicht weiterzählen.</summary>
        protected override Task OnClosed()
        {
            Lauf.Beende();
            return base.OnClosed();
        }
    }
}
