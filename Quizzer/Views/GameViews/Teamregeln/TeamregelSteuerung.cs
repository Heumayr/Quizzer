using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.DataModels.Questions.Teams;
using Quizzer.Views.GameViews.Sonderregeln;
using Quizzer.Views.GameViews.Sub;
using Quizzer.Views.StaticRessources;

namespace Quizzer.Views.GameViews.Teamregeln
{
    /// <summary>
    /// Teamregeln im Fragefenster (M37 T5, Entwurf Abschnitte 1, 4 und 7): eine Teamregel ist ein Wert von
    /// <c>CellSpecialRule</c> und läuft über denselben Ablauf wie eine Sonderregel - nur im Teamspiel, ohne Vorphase. Die
    /// Joker-Runde darf davor laufen; danach stehen die Sprecher fest (Gesperrte und Getrennte übersprungen), gehen an Hub und
    /// Telefone, und die Beratungszeit läuft, sobald die Frage lesbar ist (<see cref="Beratungszeit"/>). Der Sprecher antwortet per
    /// Tastenwahl, wo die Frage Tasten hat, sonst per Text.
    /// </summary>
    internal sealed class TeamregelSteuerung
    {
        private readonly SonderregelSteuerung regeln;
        private readonly IRegelFenster fenster;

        internal TeamregelSteuerung(SonderregelSteuerung regeln, IRegelFenster fenster)
        {
            this.regeln = regeln;
            this.fenster = fenster;
        }

        private GameGridCoordinate? Coordinate => fenster.Coordinate;

        private IEnumerable<PlayerResultContext> Karten => fenster.Karten;

        private JokerSteuerung Joker => fenster.Joker;

        /// <summary>Platzhalter der Texteingabe am Telefon des Sprechers.</summary>
        internal const string TeamregelEingabe = "Antwort eures Teams";

        private const string TeamregelBereich = "Teamregel";

        /// <summary>Die Teamregel dieser Zelle, sobald sie steht; <c>null</c> ohne.</summary>
        internal TeamregelAblauf? Regel => regeln.Regel as TeamregelAblauf;

        /// <summary>Ob an dieser Zelle eine Teamregel gespielt wurde - nach ihrer Wertung spricht im Team der Nächste.</summary>
        internal bool Vorbereitet { get; private set; }

        /// <summary>
        /// Was die Frage auf die Telefone bringt: an einer Teamregel antwortet der Sprecher per Tastenwahl oder Text; im Finale
        /// (M37 E4) antworten alle - bzw. die Sprecher - immer per Eingabe.
        /// </summary>
        internal BuzzerControlsLayout AntwortLayout
        {
            get
            {
                var layout = fenster.Question?.BuzzerControlsLayout ?? BuzzerControlsLayout.None;

                return regeln.Finale.Runde != null || Regel is { NurTexteingabe: true } ? BuzzerControlsLayout.Input
                    : Regel == null || layout is BuzzerControlsLayout.KeySelect or BuzzerControlsLayout.Input ? layout
                    : BuzzerControlsLayout.Input;
            }
        }

        /// <summary>
        /// Die Teams der Karten - nach dem Stempel wie die Teamsumme (F-M37-07), je Team die Sprecherfolge ab dessen Stand. Wer
        /// ohne Team ist, ist sein eigenes Team (fail-closed, wie die Team-Sperre am Hub).
        /// </summary>
        internal IReadOnlyList<Teamaufstellung> Aufstellung(IEnumerable<PlayerResultContext> karten)
        {
            if (Coordinate?.Game is not { } spiel)
                return [];

            return karten.Where(k => k.Player != null)
                .GroupBy(k => k.ZaehltFuerTeam(spiel) ?? k.Player.Id)
                .Select(g => AufstellungDesTeams(spiel, g.Key, g.ToList()))
                .OrderBy(t => spiel.GameTeams.FirstOrDefault(x => x.Id == t.TeamId)?.SortOrder ?? int.MaxValue)
                .ToList();
        }

        private static Teamaufstellung AufstellungDesTeams(Game spiel, Guid schluessel, IReadOnlyList<PlayerResultContext> karten)
        {
            var team = spiel.GameTeams.FirstOrDefault(t => t.Id == schluessel);
            var farbe = team != null && TeamFarben.IsValid(team.ColorIndex) ? TeamFarben.Alle[team.ColorIndex] : null;
            var mitglieder = karten.Select(k => new Teammitglied(k.Player.Id, k.Player.CalculatedDisplayName));
            var stand = team != null ? spiel.Teamstand(team.Id) : karten.Sum(k => k.Kontostand);

            return new(schluessel, team?.Name ?? "ohne Team", farbe?.Symbol ?? "–", Sprecherfolge.Folge(mitglieder, team?.SpeakerTurn ?? 0), stand);
        }

        /// <summary>
        /// Nach der Joker-Runde, vor der Frage - einmal je Zelle: wer getrennt oder per Joker gesperrt ist, spricht nicht; die
        /// Sprecher gehen an die Telefone, und die Beratungszeit läuft.
        /// </summary>
        internal async Task BereiteVorAsync()
        {
            if (Vorbereitet || Regel is not { } regel || Coordinate is not { IsDone: false })
                return;

            Vorbereitet = true;

            foreach (var karte in Karten.Where(KannNichtSprechen).ToList())
                regel.LasseGetrenntAus(karte.Player.Id);

            if (Joker.Wirksam is { } ablauf)
            {
                foreach (var (gesperrt, satz) in ablauf.Sperrsaetze)
                    regel.SperrePerJoker(gesperrt, satz);
            }

            await WendeAnAsync(regel);
            regeln.Beratungszeit.Vormerken();
        }

        /// <summary>
        /// Wer getrennt ist - oder nie ein Telefon angemeldet hat, solange sonst jemand im Team eins hat (M82). Hat keiner eins,
        /// antwortet das Team mündlich, und die Folge bleibt, wie sie ist.
        /// </summary>
        private bool KannNichtSprechen(PlayerResultContext karte)
            => karte.Player.ConnectionState switch
            {
                PlayerConnection.Disconnected => true,
                PlayerConnection.Unknown => Karten.Any(k => k.Player.ConnectionState == PlayerConnection.Connected && Teamschluessel(k) == Teamschluessel(karte)),
                _ => false,
            };

        private Guid Teamschluessel(PlayerResultContext karte)
            => (Coordinate?.Game is { } spiel ? karte.ZaehltFuerTeam(spiel) : null) ?? karte.Player.Id;

        /// <summary>Beamer, Karten und Telefone folgen den Sprechern dieser Frage.</summary>
        private async Task WendeAnAsync(TeamregelAblauf regel)
        {
            Zeige(regel);

            if (regel.ErklaertSichAmStart)
                regeln.Anzeige.ErklaereAmStart();

            foreach (var karte in Karten)
                karte.SonderregelGeaendert();

            regeln.WerteSonderregel();
            await StaticManager.BuzzerServerViewModel.SendTeamsAsync(regel.SprecherAmTelefon);
        }

        /// <param name="stand">Was unter dem Titel steht; ohne: was die Regel sagt, solange geantwortet wird.</param>
        internal void Zeige(TeamregelAblauf regel, string? stand = null)
        {
            var sekunden = Coordinate?.Game?.TeamCouncilSeconds ?? 0;
            stand ??= regel is TeamberatungAblauf && sekunden > 0
                ? $"Beratung: {sekunden} s – nur die Sprecher antworten"
                : regel.Standtext;
            var hinweis = Joker.Wirksam is { Hinweis.Length: > 0 } ablauf ? $"{regel.Hinweis} · {ablauf.Hinweis}" : regel.Hinweis;

            regeln.Anzeige.Zeige(regel.Titel, regel.Regeltext, stand, false, hinweis, TeamregelBereich);
        }

        /// <summary>
        /// „Joker-Sperre aufheben" an einer Teamregel-Zelle (E1): wer gesperrt war, spricht wieder, wenn er dran ist;
        /// <c>false</c> ohne Teamregel.
        /// </summary>
        internal async Task<bool> HebeSperreAufAsync(IReadOnlyCollection<Guid> gesperrte)
        {
            if (Regel is not { } regel)
                return false;

            regel.NimmAuslassungZurueck(gesperrte);
            await WendeAnAsync(regel);
            await regeln.SetzeAntwortendeAsync();
            return true;
        }

        /// <summary>Die Karte an einer Teamregel-Zelle: wer spricht, und der eigene Joker oder die Sperre per Joker dazu.</summary>
        internal string Abgabe(TeamregelAblauf regel, Guid spieler)
            => string.Join(" · ", new[] { regel.Abgabe(spieler), Joker.Ablauf?.Abgabe(spieler) ?? string.Empty }.Where(t => t.Length > 0));

        /// <summary>Die Frage ist zu: die Telefone zeigen wieder den Sprecher nach dem Stand - der Sprecher dieser Frage galt nur ihr.</summary>
        internal async Task RaeumeAufAsync()
        {
            if (Vorbereitet)
                await StaticManager.BuzzerServerViewModel.SendTeamsAsync();
        }
    }
}
