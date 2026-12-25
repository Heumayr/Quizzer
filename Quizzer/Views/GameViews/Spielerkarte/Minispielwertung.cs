using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Teams;
using System.Windows;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.Views.GameViews.Spielerkarte
{
    /// <summary>
    /// Das Ergebnis eines Minispiels auf der Spielerkarte (M35 B2): ein Satz dazu, was der Spieler erreicht hat, und der
    /// Vorschlag. Gerechnet wird über alle Karten im <c>PlayersResultViewModel</c>, hier nur übernommen. Nur ein <b>Wechsel</b>
    /// setzt neu - was der Spielleiter danach von Hand setzt, bleibt stehen (E1). Der Satz sagt immer, ob der Wert gewinnt, nie
    /// allein die Farbe.
    /// </summary>
    internal sealed class Minispielwertung
    {
        private const string KeineAbgabe = "Keine Abgabe – von Hand werten";

        private readonly IWertungskarte karte;
        private readonly Antworttafel tafel;

        /// <summary>Ob die Karte zuletzt gewann; <c>null</c>: kein Vorschlag.</summary>
        private bool? letzterGewinner;

        private Punktevorschlag? letzterTeamanteil;

        internal Minispielwertung(IWertungskarte karte, Antworttafel tafel)
        {
            this.karte = karte;
            this.tafel = tafel;
        }

        /// <summary>Was ein Spiel um Punkte (M35 C2) dieser Karte zuletzt vorgeschlagen hat.</summary>
        internal Punktevorschlag? LetzterVorschlag { get; private set; }

        private Guid Spieler => karte.Player.Id;

        /// <summary>M37 T8: im Teamspiel steht bei einer zusammengefassten Art das eigene Ergebnis nur im Satz, den Vorschlag setzt der Teamanteil.</summary>
        private bool WertetAlsTeam => Teamwertung.FasstMinispielZusammen(karte.Coordinate?.Game, karte.Coordinate?.QuestionBase);

        /// <summary>Mehrheit und Minderheit: die Wahl des Spielers und seine Gruppe. Wer nicht gültig gewählt hat, bekommt keinen Vorschlag.</summary>
        internal void UebernimmMehrheit(MehrheitErgebnis ergebnis, QuestionBase frage, bool minderheit)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);
            ArgumentNullException.ThrowIfNull(frage);

            if (!ergebnis.Abgaben.TryGetValue(Spieler, out var taste))
            {
                ZeigeSatz(null);
                WechsleGewinner(null);
                return;
            }

            var gewinner = ergebnis.IstGewinner(Spieler);
            var schritt = frage.Steps.FirstOrDefault(s => s.QuestionViewKey == taste);
            var gruppe = minderheit ? "kleinsten Gruppe" : "größten Gruppe";

            tafel.Zeige(
                [new Tastenantwort(taste, schritt?.Designation ?? schritt?.StepText, gewinner)],
                Visibility.Visible,
                $"{ergebnis.GruppeVon(Spieler)} von {ergebnis.Abgaben.Count} Stimmen - "
                    + (gewinner ? $"in der {gruppe}" : $"nicht in der {gruppe}"));

            WechsleGewinner(gewinner);
        }

        /// <summary>Reaktion: die beste Zeit gewinnt.</summary>
        internal void UebernimmReaktion(ReaktionErgebnis ergebnis)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);

            var gewinner = ergebnis.IstGewinner(Spieler);
            var satz = ergebnis.BestzeitVon(Spieler) is { } ms
                ? $"Beste Zeit: {ms} ms – " + (gewinner ? "die schnellste" : "nicht die schnellste")
                : ergebnis.Abgegeben.Contains(Spieler)
                    ? "Keine gültige Zeit (Frühstart oder zu langsam)"
                    : KeineAbgabe;

            UebernimmMesswertspiel(satz, gewinner);
        }

        /// <summary>Tippsprint: die meisten Tipps gewinnen.</summary>
        internal void UebernimmTippsprint(TippsprintErgebnis ergebnis)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);

            var gewinner = ergebnis.IstGewinner(Spieler);
            var satz = ergebnis.TippsVon(Spieler) is { } tipps
                ? $"{TippsprintEvaluator.Describe(tipps)} – " + (gewinner ? "die meisten" : "nicht die meisten")
                : KeineAbgabe;

            UebernimmMesswertspiel(satz, gewinner);
        }

        /// <summary>Stoppuhr: der kleinste Abstand zur Zielzeit gewinnt.</summary>
        internal void UebernimmStoppuhr(StoppuhrErgebnis ergebnis)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);

            var gewinner = ergebnis.IstGewinner(Spieler);
            var versuch = ergebnis.VersuchVon(Spieler);
            var satz = versuch == null
                ? KeineAbgabe
                : ergebnis.AbstandVon(Spieler) is { } abstand
                    ? $"Gestoppt bei {StoppuhrEvaluator.Sekunden(versuch.Millisekunden)}, "
                      + $"{StoppuhrEvaluator.DescribeDistance(abstand)} – "
                      + (gewinner ? "am nächsten dran" : "nicht am nächsten dran")
                    : "Zu spät gestoppt – keine Wertung";

            UebernimmMesswertspiel(satz, gewinner);
        }

        /// <summary>Ein Spiel um Punkte (Duell, Räuber, Teilen): Vorschlag und Satz kommen fertig.</summary>
        internal void UebernimmVorschlag(Punktevorschlag? vorschlag, string satz)
        {
            ZeigeSatz(satz);

            if (vorschlag == LetzterVorschlag || WertetAlsTeam)
                return;

            SetzeVorschlag(vorschlag, LetzterVorschlag);
            LetzterVorschlag = vorschlag;
        }

        /// <summary>Tauziehen, Stellvertreter und Staffel (M37 T9-T11): kein eigener Vorschlag, nur der Anteil des Siegerteams.</summary>
        internal void UebernimmTeamspiel(string satz, Punktevorschlag? anteil)
        {
            ZeigeSatz(satz);
            UebernimmTeamanteil(anteil);
        }

        /// <summary>Der Anteil am Teamwert (M37 T8).</summary>
        internal void UebernimmTeamanteil(Punktevorschlag? anteil)
        {
            if (anteil == letzterTeamanteil)
                return;

            SetzeVorschlag(anteil, letzterTeamanteil);
            letzterTeamanteil = anteil;
        }

        /// <summary>Ohne Sieg kein Vorschlag (E1) - ein getrenntes Telefon wertet der Spielleiter.</summary>
        private void UebernimmMesswertspiel(string satz, bool gewinner)
        {
            ZeigeSatz(satz);
            WechsleGewinner(gewinner ? true : null);
        }

        private void ZeigeSatz(string? satz) => tafel.Zeige([], Visibility.Collapsed, satz);

        /// <summary>E1: Gewinner „richtig" mit den Feldpunkten, alle anderen offen - nie „falsch".</summary>
        private void WechsleGewinner(bool? gewinner)
        {
            if (gewinner == letzterGewinner || WertetAlsTeam)
                return;

            if (gewinner == true)
                karte.Suggestion = ScoreSuggestion.Right;
            else if (letzterGewinner == true)
                karte.Suggestion = ScoreSuggestion.None;

            letzterGewinner = gewinner;
        }

        private void SetzeVorschlag(Punktevorschlag? neu, Punktevorschlag? bisher)
        {
            if (neu != null)
                karte.SchlageVor(neu.Punkte, neu.Grund);
            else if (bisher != null)
                karte.Suggestion = ScoreSuggestion.None;
        }
    }
}
