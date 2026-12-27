namespace Quizzer.Views.BuzzerViews
{
    /// <summary>
    /// Wer gerade nicht antworten darf, an Server und Live-Liste: der Spielmodus „Sperre statt Minuspunkte" (Ablauf in
    /// <c>Antwortsperre</c>) und die Regeln, die nur einige antworten lassen.
    /// </summary>
    public partial class BuzzerControlsViewModel
    {
        private IReadOnlyCollection<Guid> aussetzende = [];
        private IReadOnlyCollection<Guid>? antwortende;

        /// <summary>Diese setzen aus, mit dem Satz für ihr Telefon; leer gibt alle frei.</summary>
        public async Task SetzeAussetzendeAsync(IReadOnlyDictionary<Guid, string> saetze)
        {
            if (saetze.Count == 0 && aussetzende.Count == 0)
                return; // Der Normalfall ohne diesen Modus: nichts zu senden.

            aussetzende = saetze.Keys.ToList();
            RunOnUi(MarkiereGesperrte);

            if (BuzzerController is { } ctrl)
                await ctrl.SetSittingOutAsync(saetze);
        }

        /// <summary>Ob im Teamspiel schon das Buzzern sein Team sperrt (M37 T4) - im Sperrmodus erst die falsche Antwort.</summary>
        public void SetzeTeamSperreBeimBuzzern(bool gilt)
        {
            if (BuzzerController?.StateManager is { } zustand)
                zustand.TeamBuzzLock.Enabled = gilt;
        }

        /// <summary>Experte, Auktion, Allianz, „Top 10", Joker: auf die Übrigen wartet niemand; <c>null</c>: alle antworten.</summary>
        private void MerkeAntwortende(IReadOnlyCollection<Guid>? nur)
        {
            antwortende = nur;
            RunOnUi(MarkiereGesperrte);
        }

        private void MarkiereGesperrte()
        {
            foreach (var eintrag in LivePlayers)
            {
                eintrag.SetLocked(aussetzende.Contains(eintrag.PlayerId));
                eintrag.SetNichtDran(antwortende?.Contains(eintrag.PlayerId) == false);
            }
        }
    }
}
