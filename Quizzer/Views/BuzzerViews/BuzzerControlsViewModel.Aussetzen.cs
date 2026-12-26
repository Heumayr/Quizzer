namespace Quizzer.Views.BuzzerViews
{
    /// <summary>Der Spielmodus „Sperre statt Minuspunkte" an Server und Live-Liste; der Ablauf steht in <c>Antwortsperre</c>.</summary>
    public partial class BuzzerControlsViewModel
    {
        private IReadOnlyCollection<Guid> aussetzende = [];

        /// <summary>Diese setzen aus, mit dem Satz für ihr Telefon; leer gibt alle frei.</summary>
        public async Task SetzeAussetzendeAsync(IReadOnlyDictionary<Guid, string> saetze)
        {
            if (saetze.Count == 0 && aussetzende.Count == 0)
                return; // Der Normalfall ohne diesen Modus: nichts zu senden.

            aussetzende = saetze.Keys.ToList();
            RunOnUi(MarkiereAussetzende);

            if (BuzzerController is { } ctrl)
                await ctrl.SetSittingOutAsync(saetze);
        }

        /// <summary>Ob im Teamspiel schon das Buzzern sein Team sperrt (M37 T4) - im Sperrmodus erst die falsche Antwort.</summary>
        public void SetzeTeamSperreBeimBuzzern(bool gilt)
        {
            if (BuzzerController?.StateManager is { } zustand)
                zustand.TeamBuzzLock.Enabled = gilt;
        }

        private void MarkiereAussetzende()
        {
            foreach (var eintrag in LivePlayers)
                eintrag.SetLocked(aussetzende.Contains(eintrag.PlayerId));
        }
    }
}
