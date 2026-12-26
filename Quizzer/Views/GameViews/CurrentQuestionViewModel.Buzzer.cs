using LocalBuzzer.Service.Base.States;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.Fragefenster;
using Quizzer.Views.GameViews.Sonderregeln;
using System.Collections.Concurrent;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Buzzer-Teil der Frageansicht: welches Layout die Frage auf die Telefone bringt und was
    /// mit den Rueckmeldungen geschieht.
    /// </summary>
    public partial class CurrentQuestionViewModel
    {
        private async Task PrepareBuzzerlayoutAsync()
        {
            if (BuzzerControlsViewModel == null || Coordinate == null)
            {
                // Nicht stumm: der Hinweis trägt den Grund ins Fenster.
                Buzzerhinweis.Melde();

                return;
            }

            // Sonderregel (M35 C3): erst die Vorphase - die Frage kommt, wenn sie zu ist.
            if (await Regeln.StarteVorphaseAsync())
                return;

            // Joker-Runde (M35 C7b): nur ohne Sonderregel und Minispiel - die Frage kommt, wenn sie zu ist.
            if (await Joker.StarteRundeAsync())
                return;

            // „Top 10" (M54): reihum, jeder Zug eine eigene Runde - ohne Joker und Regeln.
            if (await Top10.StarteAsync())
                return;

            // Teamregel (M37 T5): nach den Jokern die Sprecher - an Hub und Telefone, dazu die Beratungszeit.
            await Regeln.Team.BereiteVorAsync();

            // Auktion, Experte, Allianz (M35 C3b), Teamregel: nur einige duerfen antworten - am Server geprueft.
            await Regeln.SetzeAntwortendeAsync();

            var layout = Regeln.Team.AntwortLayout;

            // R5-2: eine Teamregel ohne Vorphase steht erst jetzt - sonst schickte „Runde zuruecksetzen" weiter das Layout der Frage.
            OnPropertyChanged(nameof(CurrentBuzzerLayout));

            // Der Spielleiter soll waehrend der Runde sehen, worauf er wartet und was richtig
            // waere - bis hierher stand beides erst im Ergebnisfenster, also erst danach.
            BuzzerControlsViewModel.SetRoundInfo(Question);

            switch (layout)
            {
                case BuzzerControlsLayout.None:
                    break;

                case BuzzerControlsLayout.Buzzer:
                    BuzzerControlsViewModel.WinnerDeclared = OnWinnerDeclared;
                    break;

                case BuzzerControlsLayout.KeySelect:
                    // M37 T7: die Team-Abstimmung zeigt ab diesem Ausspielen Stimme und Stand des eigenen Teams.
                    Regeln.TeamAbstimmung.Starte();
                    Publikum.Oeffne(Question);

                    var tasten = Tastenwahl.Fuer(Question);

                    await BuzzerControlsViewModel.SetKeySelectorDictionary(
                        tasten.Tasten,
                        tasten.Erlaubt,
                        Question?.ShowTextOnKeySelect ?? true,
                        Question?.Id,
                        tasten.Reihenfolge,
                        tasten.Begriffe,
                        tasten.WahrFalsch,
                        Aufdeckung.Tasten);

                    BuzzerControlsViewModel.PlayerSelectedKeys = OnPlayerSelectedKeys;
                    BuzzerControlsViewModel.AllPlayersSelectedKeys = OnAllPlayersSelectedKeys;

                    break;

                case BuzzerControlsLayout.Input:
                    await BereiteEingabeVorAsync(BuzzerControlsViewModel);

                    // M37 E4: im Finale gibt jeder genau einmal ab.
                    Regeln.Finale.BereiteAntwortenVor();

                    BuzzerControlsViewModel.PlayerSubmittedInput = OnPlayerSubmittedInput;
                    BuzzerControlsViewModel.AllPlayersSubmittedInput = OnAllPlayersSubmittedInput;

                    break;

                case BuzzerControlsLayout.Minigame:
                    Minispielsteuerung.PrepareMinigame();

                    break;
            }

            // Erst das Ausspielen bringt das Layout auf die Telefone: nur ResetRoundAsync ruft
            // StateManager.ResetLayouts und schickt StateChanged an alle Clients.
            //
            // Frueher stand das allein im Buzzer-Zweig. Bei Multiple Choice und bei der
            // Schaetzfrage wurden die Angaben zwar gesetzt, aber nie verschickt - CurrentLayout
            // blieb None, CurrentState null, und damit blieb jeder Spieler gesperrt. Am Telefon
            // sah das aus, als bestuende keine Verbindung.
            if (layout != BuzzerControlsLayout.None && !Coordinate.IsDone)
            {
                await BuzzerControlsViewModel.ResetRoundAsync(CurrentBuzzerLayout);
            }

            // V22: erst nach dem Ausspielen - das setzt selbst zurueck.
            MeldeAntwortRundeAn(layout);
            Antwortzeit.FrageAusgespielt();
        }

        /// <summary>Was auf den Telefonen steht: ein Feld fuer Zahl, Datum oder Text - oder das Bild, auf das getippt wird.</summary>
        private async Task BereiteEingabeVorAsync(BuzzerControlsViewModel steuerung)
        {
            if (Question is AppreciateQestion appreciate)
                await steuerung.SetInputInfo(appreciate.ValueKind, appreciate.Unit, appreciate.Id);
            else if (Question is LocationQuestion ort)
            {
                if (Ortsbild.FuerTelefone(ort) is { } bild)
                    steuerung.SetImageInputInfo(bild, "Tippe auf die richtige Stelle", ort.Id);
                else
                    steuerung.SetTextInputInfo("Das Bild fehlt – beschreibe die Stelle", ort.Id);
            }
            else if (Regeln.Team.Regel != null || Regeln.Finale.Runde != null)
                steuerung.SetTextInputInfo(Regeln.Team.Regel?.Eingabehinweis ?? FinaleAufloesung.FinaleEingabe, Question?.Id);
            else
                steuerung.SetTextInputInfo("Deine Antwort", Question?.Id);
        }

        private async Task OnAllPlayersSelectedKeys(ConcurrentDictionary<Guid, BuzzerKeySelector.SelectionResult> dictionary)
        {
            Regeln.Beratungszeit.Abgegeben(); // R5-5
            Antwortzeit.Beantwortet();
            PlayersResultViewModel?.SelectionResultsDic = dictionary;
            await Regeln.TeamAbstimmung.AbstimmungZuAsync(dictionary);
            await OpenResultsAsync();
        }

        private async Task OnPlayerSelectedKeys(BuzzerKeySelector.SelectionResult result)
        {
            PlayersResultViewModel?.SetSelectionResult(result);
            await OpenResultsAsync();
        }

        /// <summary>Ein einzelner Spieler hat etwas eingegeben - Ergebnisfenster nachziehen.</summary>
        private async Task OnPlayerSubmittedInput(BuzzerInputState.InputResult result)
        {
            PlayersResultViewModel?.SetInputResult(result);
            await OpenResultsAsync();
        }

        /// <summary>Alle haben abgegeben: die Auswertung legt ihren Vorschlag auf die Karten, dann geht das Ergebnisfenster auf.</summary>
        private async Task OnAllPlayersSubmittedInput(ConcurrentDictionary<Guid, BuzzerInputState.InputResult> inputs)
        {
            Regeln.Beratungszeit.Abgegeben(); // R5-5
            Antwortzeit.Beantwortet();
            Aufdecken.Gebuzzert();
            Schaetzung.Werte(inputs);

            // M37 E4: erst jetzt darf das Finale aufgelöst werden - vorher läse jemand am Beamer ab. Ebenso der Vergleich (M37 T6).
            Regeln.Finale.AntwortenGeschlossen();
            Regeln.GleichGedacht.AntwortenZu(inputs);

            await OpenResultsAsync();
        }

        /// <summary>
        /// Nur fuer Tests: speist die Tipps ein, als kaemen sie ueber den Buzzer herein.
        /// Im laufenden Programm ruft das der BuzzerEventBus.
        /// </summary>
        internal Task SubmitAllForTestAsync(ConcurrentDictionary<Guid, BuzzerInputState.InputResult> inputs)
            => OnAllPlayersSubmittedInput(inputs);

        private async Task ClearBuzzerLayouts()
        {
            // M35 C7b: ohne Wertung gehen die Joker dieser Frage wieder auf - auch ohne laufenden Server.
            await Joker.RaeumeAufAsync();

            if (BuzzerControlsViewModel != null)
            {
                //buzzer
                BuzzerControlsViewModel.WinnerDeclared = null;

                //kex select
                await BuzzerControlsViewModel.SetKeySelectorDictionary(null);
                BuzzerControlsViewModel.PlayerSelectedKeys = null;
                BuzzerControlsViewModel.AllPlayersSelectedKeys = null;

                //schaetzfrage
                BuzzerControlsViewModel.PlayerSubmittedInput = null;
                BuzzerControlsViewModel.AllPlayersSubmittedInput = null;
                BuzzerControlsViewModel.AnswerRoundReset = null; // V22: vor dem Zuruecksetzen unten - das Schliessen leert keine Karten
                Schaetzung.Leere();
                Top10.Raeume();
                Minispielsteuerung.ClearMinigame();
                Regeln.Raeume();
                await Regeln.Team.RaeumeAufAsync();
                BuzzerControlsViewModel.ClearTeamLock(); // M37 T4: die Team-Sperre gilt nur dieser Frage (F-M37-09)
                BuzzerControlsViewModel.BeendeTeamAbstimmung(); // M37 T7
                Publikum.Schliesse(); // E07
                BuzzerControlsViewModel.SetRoundInfo(null);

                await BuzzerControlsViewModel.ResetRoundAsync(null);
            }
        }

        /// <summary>Was gerade auf den Telefonen liegt - in der Vorphase einer Sonderregel deren Rahmen (M35 C3).</summary>
        public BuzzerControlsLayout CurrentBuzzerLayout
            => VorphaseLaeuft ? BuzzerControlsLayout.Minigame : Regeln.Team.AntwortLayout;
    }
}
