using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Teams;
using Quizzer.Views.GameViews.Sonderregeln;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Teamregeln
{
    /// <summary>
    /// Die Beratungszeit der Teamberatung (M37 T5, R5-5): sie läuft ab dem ersten Inhaltsschritt - auf dem Startbildschirm zeigt
    /// der Beamer nur die Fragenart, die Frage ist noch nicht lesbar. Sie endet früh, wenn alle Sprecher abgegeben haben. Ist
    /// sie um, nehmen die Telefone nichts mehr an - wie beim Countdown von Hand.
    /// </summary>
    internal sealed class Beratungszeit
    {
        private readonly SonderregelSteuerung regeln;
        private readonly IRegelFenster fenster;

        internal Beratungszeit(SonderregelSteuerung regeln, IRegelFenster fenster)
        {
            this.regeln = regeln;
            this.fenster = fenster;
        }

        private GameGridCoordinate? Coordinate => fenster.Coordinate;

        private CountdownViewModel? Countdown => fenster.Countdown;

        /// <summary>Die Sprecher stehen, die Uhr wartet darauf, dass der Beamer die Frage zeigt.</summary>
        private bool beratungszeitFaellig;

        /// <summary>Ob die laufende Uhr die Beratungszeit ist - nur sie endet mit der letzten Abgabe der Sprecher.</summary>
        private bool beratungszeitLaeuft;

        private bool HatBeratungszeit => regeln.Regel is TeamberatungAblauf && Coordinate?.Game is { TeamCouncilSeconds: > 0 };

        /// <summary>Die Sprecher stehen fest: die Uhr läuft, sobald die Frage lesbar ist - steht sie schon, sofort.</summary>
        internal void Vormerken()
        {
            beratungszeitFaellig = HatBeratungszeit;
            StarteWennLesbar();
        }

        /// <summary>Bei jedem Schrittwechsel: einmal je Runde, sobald ein Schritt nach dem Startbildschirm am Beamer steht.</summary>
        internal void StarteWennLesbar()
        {
            if (!beratungszeitFaellig || !fenster.FrageLesbar)
                return;

            beratungszeitFaellig = false;
            Starte();
        }

        private void Starte()
        {
            if (!HatBeratungszeit || Coordinate?.Game is not { } spiel)
                return;

            var buzzer = fenster.BuzzerControlsViewModel;
            beratungszeitLaeuft = true;
            Countdown?.Starte(Math.Min(spiel.TeamCouncilSeconds, TeamGrenzen.MaxCouncilSeconds), () =>
            {
                beratungszeitLaeuft = false;
                _ = buzzer?.SperreWegenZeitAsync();
            });
        }

        /// <summary>P2-2: „Runde zurücksetzen" hebt am Hub die Zeitsperre auf - die Beratungszeit läuft neu, sobald die Frage lesbar ist.</summary>
        internal void NachZuruecksetzen()
        {
            if (regeln.Team.Vorbereitet)
                Vormerken();
        }

        /// <summary>P4-2: die Spielleitung hat eine eigene Uhr gestartet - die Sprecher beenden sie nicht.</summary>
        internal void EigeneUhrLaeuft() => beratungszeitLaeuft = false;

        /// <summary>Alle Sprecher haben abgegeben: die Beratung ist vorbei, die Uhr hält an (ohne Zeitsperre - die Runde ist zu).</summary>
        internal void Abgegeben()
        {
            beratungszeitFaellig = false;

            if (!beratungszeitLaeuft)
                return;

            beratungszeitLaeuft = false;
            Countdown?.Stoppe();
        }
    }
}
