using LocalBuzzer.Service.Base.States;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Top10;
using Quizzer.Views.GameViews.Sub;
using System.Collections.Concurrent;
using System.Windows;

namespace Quizzer.Views.GameViews.Top10
{
    /// <summary>
    /// „Top 10" am Fragefenster (M54): jeder Zug ist eine eigene Eingaberunde, in der nur einer antworten darf. Gewertet wird in
    /// <see cref="Top10Ablauf"/>; die Liste bleibt am Laptop, auf die Telefone gehen nur Name und Aufforderung.
    /// </summary>
    public sealed class Top10Steuerung : UcViewModelBase
    {
        private readonly ITop10Fenster fenster;
        private readonly HashSet<Guid> vorgeschlagen = [];
        private Top10Ablauf? ablauf;
        private AsyncRelayCommand? geltenLassenCommand;
        private AsyncRelayCommand? danebenCommand;
        private AsyncRelayCommand? zuruecknehmenCommand;

        internal Top10Steuerung(ITop10Fenster fenster) => this.fenster = fenster;

        private TopListQuestion? Frage => fenster.Question as TopListQuestion;

        /// <summary>Vor dem Spiel und in der Vorschau des Editors steht die Tafel mit lauter verdeckten Plätzen.</summary>
        private Top10Ablauf Stand => ablauf ?? new Top10Ablauf(Begriffsliste.Lies(Frage?.Entries), []);

        public Visibility SteuerungVisibility => ablauf != null ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>„Anna ist an der Reihe", am Ende der Sieger - groß am Beamer.</summary>
        public string Kopfzeile => ablauf == null ? string.Empty
            : ablauf.AnDerReihe is { } spieler ? $"{Name(spieler)} ist an der Reihe"
            : ablauf.Sieger.Count > 0 ? $"Gewonnen: {Namen(ablauf.Sieger)}"
            : "Niemand ist übrig";

        /// <summary>Was mit der letzten Nennung geschehen ist.</summary>
        public string Meldung { get; private set; } = string.Empty;

        /// <summary>„Noch dabei: … · Ausgeschieden: …"</summary>
        public string Teilnehmerzeile
        {
            get
            {
                if (ablauf == null)
                    return string.Empty;

                var raus = ablauf.Teilnehmer.Except(ablauf.Dabei).ToList();

                return $"Noch dabei: {(ablauf.Dabei.Count > 0 ? Namen(ablauf.Dabei) : "niemand")}"
                     + (raus.Count > 0 ? $" · Ausgeschieden: {Namen(raus)}" : string.Empty);
            }
        }

        /// <summary>Alle Plätze mit Namen - für die Spielleitung und den Abschluss.</summary>
        public IReadOnlyList<Top10Zeile> Loesung => [.. Stand.Plaetze.Select(p => Zeile(p, zeigeAlles: true))];

        /// <summary>Die Tafel in Spalten; verdeckte Plätze tragen nur ihre Nummer.</summary>
        public IReadOnlyList<IReadOnlyList<Top10Zeile>> Tafel => Spalten(zeigeAlles: false);

        public IReadOnlyList<IReadOnlyList<Top10Zeile>> Loesungstafel => Spalten(zeigeAlles: true);

        public AsyncRelayCommand GeltenLassenCommand => geltenLassenCommand ??= new AsyncRelayCommand(
            p => ZieheAsync(p is Top10Zeile zeile && ablauf?.DeckeAuf(zeile.Nummer) == true, "Die Spielleitung lässt gelten."),
            p => Spielbar && p is Top10Zeile { Offen: false } && ablauf?.AnDerReihe != null);

        public AsyncRelayCommand DanebenCommand => danebenCommand ??= new AsyncRelayCommand(
            _ => ScheideAusAsync(),
            _ => Spielbar && ablauf?.AnDerReihe != null);

        public AsyncRelayCommand ZuruecknehmenCommand => zuruecknehmenCommand ??= new AsyncRelayCommand(
            _ => ZieheAsync(ablauf?.NimmZurueck() == true, "Der letzte Zug ist zurückgenommen."),
            _ => Spielbar && ablauf?.KannZurueck == true);

        private bool Spielbar => ablauf != null && !fenster.IstGebucht;

        /// <summary><c>true</c>: diese Frage spielt „Top 10" und hat die Telefone übernommen.</summary>
        internal async Task<bool> StarteAsync()
        {
            if (Frage is not { } frage || fenster.IstGebucht || fenster.BuzzerControlsViewModel is not { } steuerung)
                return Frage != null;

            var reihenfolge = Top10Ablauf.Zugfolge([.. fenster.Karten.Select(k => (k.Player.Id, k.Kontostand))]);
            ablauf = new Top10Ablauf(Begriffsliste.Lies(frage.Entries), reihenfolge);
            Meldung = string.Empty;

            steuerung.SetRoundInfo(frage);
            steuerung.AllPlayersSubmittedInput = OnNennungAsync;

            // Jeder Zug beginnt eine neue Runde - der Rückweg der gewöhnlichen Frage leerte dabei jedes Mal die Karten.
            steuerung.AnswerRoundReset = null;

            Melde();
            await SpieleZugAusAsync();
            return true;
        }

        /// <summary>Die Frage ist zu.</summary>
        internal void Raeume()
        {
            if (ablauf == null)
                return;

            ablauf = null;
            vorgeschlagen.Clear();
            Meldung = string.Empty;
            fenster.BuzzerControlsViewModel?.ClearAnswerers();
            Melde();
        }

        /// <summary>Der Zug ist zu: mit einer Nennung - oder ohne, wenn die Spielleitung die Runde schließt. Das gilt als gepasst.</summary>
        internal Task OnNennungAsync(ConcurrentDictionary<Guid, BuzzerInputState.InputResult> eingaben)
        {
            if (ablauf?.AnDerReihe is not { } spieler)
                return Task.CompletedTask;

            var tipp = eingaben.TryGetValue(spieler, out var eingabe) ? eingabe.Value : string.Empty;

            if (string.IsNullOrWhiteSpace(tipp))
                return ScheideAusAsync();

            var satz = ablauf.Nenne(tipp) switch
            {
                Top10Urteil.Treffer => $"{Name(spieler)}: „{tipp}“ steht auf der Liste.",
                Top10Urteil.SchonGenannt => $"{Name(spieler)}: „{tipp}“ war schon dran – noch ein Versuch.",
                _ => $"{Name(spieler)}: „{tipp}“ steht nicht auf der Liste – ausgeschieden.",
            };

            return ZieheAsync(true, satz);
        }

        private Task ScheideAusAsync()
        {
            var satz = ablauf?.AnDerReihe is { } spieler ? $"{Name(spieler)} ist ausgeschieden." : string.Empty;

            return ZieheAsync(ablauf?.ScheideAus() == true, satz);
        }

        private async Task ZieheAsync(bool geaendert, string meldung)
        {
            if (!geaendert)
                return;

            Meldung = meldung;
            SchlageSiegerVor();
            Melde();
            await SpieleZugAusAsync();

            if (ablauf?.Beendet == true)
                await fenster.OpenResultsAsync();
        }

        /// <summary>„richtig" für die Sieger - und zurück, wenn der letzte Zug zurückgenommen wird. Was von Hand gesetzt ist, bleibt.</summary>
        private void SchlageSiegerVor()
        {
            var sieger = ablauf?.Sieger ?? [];

            foreach (var karte in fenster.Karten)
            {
                if (sieger.Contains(karte.Player.Id) && vorgeschlagen.Add(karte.Player.Id))
                    karte.Suggestion = PlayerResultContext.ScoreSuggestion.Right;
                else if (!sieger.Contains(karte.Player.Id) && vorgeschlagen.Remove(karte.Player.Id)
                         && karte.Suggestion == PlayerResultContext.ScoreSuggestion.Right)
                    karte.Suggestion = PlayerResultContext.ScoreSuggestion.None;
            }
        }

        private async Task SpieleZugAusAsync()
        {
            if (ablauf == null || fenster.BuzzerControlsViewModel is not { } steuerung)
                return;

            var dran = ablauf.AnDerReihe;
            var saetze = ablauf.Teilnehmer.Where(id => id != dran).ToDictionary(id => id, id =>
                dran == null || ablauf.Dabei.Contains(id) ? $"{Kopfzeile}." : $"Du bist ausgeschieden. {Kopfzeile}.");

            await steuerung.SetAnswerersAsync(dran is { } spieler ? [spieler] : [], saetze);

            if (dran == null)
                return;

            steuerung.SetTextInputInfo("Du bist dran: nenne einen Begriff", Frage?.Id);
            await steuerung.ResetRoundAsync(BuzzerControlsLayout.Input);
        }

        private Top10Zeile Zeile(Top10Platz platz, bool zeigeAlles)
            => new(platz.Nummer, platz.Offen || zeigeAlles ? platz.Name : string.Empty, platz.Offen, platz.Von is { } von ? Name(von) : string.Empty);

        /// <summary>Bis sechs Plätze eine Spalte, bis vierzehn zwei - spaltenweise gezählt, wie man eine Rangliste liest.</summary>
        private IReadOnlyList<IReadOnlyList<Top10Zeile>> Spalten(bool zeigeAlles)
        {
            var zeilen = Stand.Plaetze.Select(p => Zeile(p, zeigeAlles)).ToList();
            var spalten = zeilen.Count <= 6 ? 1 : zeilen.Count <= 14 ? 2 : 3;

            return [.. zeilen.Chunk(Math.Max(1, (int)Math.Ceiling(zeilen.Count / (double)spalten)))];
        }

        private string Name(Guid id) => fenster.Karten.FirstOrDefault(k => k.Player.Id == id)?.Player.CalculatedDisplayName ?? "?";

        private string Namen(IEnumerable<Guid> ids) => string.Join(", ", ids.Select(Name));

        private void Melde()
        {
            foreach (var name in new[] { nameof(SteuerungVisibility), nameof(Kopfzeile), nameof(Meldung), nameof(Teilnehmerzeile),
                         nameof(Loesung), nameof(Tafel), nameof(Loesungstafel) })
                OnPropertyChanged(name);
        }
    }
}
