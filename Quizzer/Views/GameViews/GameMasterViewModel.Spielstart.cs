using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Teams;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Was vor dem Start eines Spiels geprüft wird.
    /// <para>
    /// Eigene Teildatei, weil <c>GameMasterViewModel.cs</c> über der Größen-Obergrenze liegt und
    /// durch eine Änderung nicht länger werden darf.
    /// </para>
    /// </summary>
    public partial class GameMasterViewModel
    {
        /// <summary>
        /// Die harten Voraussetzungen. Fehlt eine, startet das Spiel nicht.
        /// </summary>
        internal static bool Startbar(Game dbGame)
        {
            // Ueber UserPrompt statt MessageBox.Show: der Weg ist in Tests austauschbar, und
            // ein ViewModel soll kein Fenster kennen. Umgestellt 2026-09-06, dabei ins Deutsche.
            var errors = new List<string>();

            if (dbGame.ModeratorPlayerId == null || dbGame.ModeratorPlayerId == Guid.Empty || dbGame.Moderator == null)
            {
                errors.Add("Dem Spiel fehlt der Moderator (Gamemaster). Er wird beim Start gesetzt - wer das Spiel startet, leitet es.");
            }

            if (!dbGame.Players.Any())
            {
                errors.Add("Dem Spiel ist kein Mitspieler zugeordnet. Mindestens einer muss beim "
                         + "Start ausgewählt werden.");
            }

            // Nur die belegten Zellen zaehlen. Der Rasteraufbau legt fuer JEDE Position eine
            // Zeile an - gegen GameGridCoordinates.Count geprueft feuerte diese Stelle nie, und
            // ein Spielfeld ganz ohne Frage liess sich starten. Gemessen 2026-09-07, dieselbe
            // Familie wie IsGameFinished und CalculatetThreshold.
            if (!dbGame.SpielbareZellen.Any())
            {
                errors.Add("Dem Spielfeld ist keine Frage zugewiesen. Mindestens eine muss im "
                         + "Spielaufbau auf eine Zelle gelegt werden.");
            }

            // M37 T2: im Teamspiel mindestens zwei Teams, und jeder Mitspieler ausser dem Spielleiter in einem.
            errors.AddRange(Teamzuordnung.Startfehler(dbGame));

            if (errors.Any())
            {
                UserPrompt.Inform(
                    string.Join(Environment.NewLine + Environment.NewLine, errors),
                    "Spiel lässt sich nicht starten");

                return false;
            }

            return true;
        }

        /// <summary>
        /// Prüft die Voraussetzungen und danach die zugewiesenen Fragen.
        /// </summary>
        internal static async Task<bool> StartbarAsync(Game dbGame)
        {
            if (!Startbar(dbGame))
                return false;

            return await UnspielbareFragenAbgeklaertAsync(dbGame);
        }

        /// <summary>
        /// Nennt die Fragen im Spielfeld, die sich nicht ordentlich spielen lassen - und fragt,
        /// ob trotzdem gestartet werden soll.
        /// <para>
        /// <b>Der Fragenprüfer hält nur das Speichern an.</b> Eine Frage kann nach dem Zuweisen
        /// ungültig werden - durch eine Typumwandlung, durch das Entfernen ihres letzten
        /// Lösungsschritts, oder weil sie aus einer Zeit vor dem Prüfer stammt. Bis zum
        /// 2026-09-07 fiel das erst auf, wenn der Spielleiter die Zelle vor Gästen öffnete.
        /// </para>
        /// <para>
        /// <b>Gemessen an der Spieldatenbank am 2026-09-07:</b> von 23 zugewiesenen Fragen
        /// wurden zwei beanstandet - eine Multiple-Choice-Frage ohne markierte Lösung und eine
        /// Schätzfrage, die von ihrem Profil abweicht.
        /// </para>
        /// <para>
        /// <b>Es wird gefragt, nicht abgewiesen.</b> Die übrigen Fragen sind spielbar, und der
        /// Spielleiter kann die eine Zelle auslassen - das ist seine Entscheidung, nicht die des
        /// Programms.
        /// </para>
        /// </summary>
        private static async Task<bool> UnspielbareFragenAbgeklaertAsync(Game dbGame)
        {
            var beanstandet = new List<string>();
            var angemerkt = new List<string>();

            using (var ctrl = new QuestionBasesController())
            {
                var zellen = dbGame.SpielbareZellen.ToList();
                var fragen = await ctrl.GetManyAsync(zellen.Select(z => z.QuestionBaseId!.Value));

                foreach (var zelle in zellen)
                {
                    if (!fragen.TryGetValue(zelle.QuestionBaseId!.Value, out var frage))
                    {
                        beanstandet.Add($"Zelle {zelle.X + 1}/{zelle.Y + 1}: die Frage gibt es nicht mehr.");
                        continue;
                    }

                    Befunde(frage, dbGame.Players.Count(), beanstandet, angemerkt);

                    // M37 T8/T9: ein Minispiel, das im Teamspiel nicht - oder nur dort - gespielt wird oder keinen Gegner hat.
                    foreach (var befund in frage is MinigameQuestion minispiel ? MinigameChecks.ForTeams(minispiel, dbGame) : [])
                        (befund.IsError ? beanstandet : angemerkt).Add($"{frage.Designation}: {befund.Message}");

                    // M35 C3: eine Sonderregel, die nicht gespielt wird (Minispiel, unbekannt, passt nicht zum Teamspiel) - als Warnung.
                    if (DataModels.Questions.Sonderregeln.Sonderregelraster.Startbefund(zelle, frage, dbGame.IsTeamGame) is { } regel)
                        angemerkt.Add(regel.Message);
                }
            }

            // M37 T2: ein leeres Team haelt den Start nicht an, faellt aber am Beamer auf.
            angemerkt.AddRange(Teamzuordnung.Startwarnungen(dbGame));

            // M37 E4: ein zweites Finale (aus Buendel oder Abgleich) wird gespielt, faellt aber vorher auf.
            angemerkt.AddRange(DataModels.Questions.Sonderregeln.Sonderregelraster.Spielbefunde(dbGame.GameGridCoordinates).Select(b => b.Message));

            return StartFreigegeben(beanstandet, angemerkt);
        }

        /// <summary>
        /// Was eine Frage zum Start beitraegt: die Pruefung der Frage selbst und, bei einem Minispiel,
        /// was erst das Spiel weiss - die Zahl der Mitspieler (V2, M35 B2). Ohne Datenbank pruefbar.
        /// </summary>
        internal static void Befunde(
            QuestionBase frage, int spielerzahl, List<string> beanstandet, List<string> angemerkt)
        {
            var geprueft = QuestionValidator.Validate(frage).ToList();

            if (frage is MinigameQuestion minispiel)
                geprueft.AddRange(MinigameChecks.ForPlayers(minispiel, spielerzahl));

            var fehler = geprueft.Where(i => i.IsError).Select(i => i.Message).ToList();

            if (fehler.Count > 0)
                beanstandet.Add($"{frage.Designation}: {string.Join(" ", fehler)}");

            var warnungen = geprueft.Where(i => !i.IsError).Select(i => i.Message).ToList();

            if (warnungen.Count > 0)
                angemerkt.Add($"{frage.Designation}: {string.Join(" ", warnungen)}");
        }

        /// <summary>
        /// Legt dem Spielleiter vor, was an den Fragen auffiel - und lässt ihn entscheiden.
        /// <para>
        /// <b>Die Warnungen kamen am 2026-09-09 dazu.</b> Bis dahin filterte der Spielstart auf
        /// <c>IsError</c>, und alles Schwächere blieb ungesagt - <i>sichtbar wurde es damit erst
        /// vor Gästen.</i> Gemessen am selben Tag über alle drei Spiele: <b>drei</b> Warnungen
        /// im ganzen Bestand, und der Demo-Abend trägt <b>keine</b>. Die Anzeige kostet also
        /// nichts und deckt den Fall, für den es sie gibt.
        /// </para>
        /// <para>
        /// <b>Zwei Sätze, nicht einer:</b> ein Fehler heißt „lässt sich nicht ordentlich
        /// spielen", eine Warnung heißt „fällt vielleicht auf". Beides in einen Topf zu werfen
        /// macht aus jeder Kleinigkeit einen Defekt - und aus jedem Defekt eine Kleinigkeit.
        /// </para>
        /// </summary>
        internal static bool StartFreigegeben(List<string> beanstandet, List<string> angemerkt)
        {
            if (beanstandet.Count == 0 && angemerkt.Count == 0)
                return true;

            var text = new List<string>();

            if (beanstandet.Count > 0)
            {
                text.Add(beanstandet.Count == 1
                    ? "Eine Frage im Spielfeld lässt sich nicht ordentlich spielen:"
                    : $"{beanstandet.Count} Fragen im Spielfeld lassen sich nicht ordentlich spielen:");

                text.Add(string.Empty);
                text.AddRange(beanstandet);
            }

            if (angemerkt.Count > 0)
            {
                if (text.Count > 0)
                    text.Add(string.Empty);

                text.Add(angemerkt.Count == 1
                    ? "Und eines fällt am Abend vielleicht auf:"
                    : $"Und {angemerkt.Count} Dinge fallen am Abend vielleicht auf:");

                text.Add(string.Empty);
                text.AddRange(angemerkt);
            }

            text.Add(string.Empty);
            text.Add("Trotzdem starten? Die übrigen Zellen sind davon nicht betroffen.");

            return UserPrompt.Confirm(string.Join(Environment.NewLine, text), "Spiel starten");
        }

        /// <summary>
        /// Setzt das Spiel zurück, wenn der Haken „Beim Start zurücksetzen" gesetzt ist, und
        /// schreibt in jedem Fall den Spielzustand fest.
        /// <para>
        /// <b>Die Phase gehört mit zurück.</b> <c>ResetGameResultsAsync</c> setzt nur die
        /// <i>Zellen</i> zurück; <c>Game.Phase</c> ist eine eigene Spalte und überlebte jedes
        /// Zurücksetzen. Ein Spiel, das einmal in Phase 3 gelaufen war, startete damit wieder in
        /// Phase 3 - und weil <c>SetPhaseAndSetCoordinatesPhase</c> gleich danach die Phase in
        /// jede offene Zelle schreibt und die Punkte neu rechnet, war <b>jede Frage des zweiten
        /// Abends das Dreifache wert</b>.
        /// </para>
        /// <para>
        /// <b>Gemessen 2026-09-07 an der Spieldatenbank:</b> beide echten Spiele standen auf
        /// Phase 3, eine Zelle auf 1800 statt 600 Punkten.
        /// </para>
        /// <para>
        /// <b>Ein fortgesetztes Spiel bleibt in seiner Phase</b> - das ist kein Defekt, sondern
        /// der Sinn der Sache. Zurückgesetzt wird nur, was auch zurückgesetzt wurde.
        /// </para>
        /// </summary>
        private static async Task<Game> ZuruecksetzenWennGewuenschtAsync(Guid gameId, Game dbGame)
        {
            // Der Haken wird nur geloescht, wenn wirklich zurueckgesetzt wurde. Verneint der
            // Spielleiter die Rueckfrage, bleibt er stehen - sonst kaeme sie beim naechsten
            // Start gar nicht mehr, und er muesste den Haken im Aufbau neu setzen, ohne zu
            // wissen warum.
            if (dbGame.Restart && await EditGameViewModel.ResetGameResultsAsync(dbGame))
            {
                using var ctrlGamesAfterReset = new GamesController();
                dbGame = (await ctrlGamesAfterReset.GetAsync(gameId)) ?? throw new Exception("Game could not be loaded");

                dbGame.Restart = false;

                // Die Phase gehoert mit zurueck: ResetGameResultsAsync setzt nur die ZELLEN,
                // und Game.Phase ueberlebte jedes Zuruecksetzen - jede Frage des zweiten
                // Abends war dann das Dreifache wert (gemessen 2026-09-07). HIER, weil das
                // Spiel eine Zeile darueber frisch gelesen wird.
                dbGame.Phase = 1;

                if (dbGame.State != GameState.Finished)
                    dbGame.State = GameState.InProgress;

                await ctrlGamesAfterReset.UpdateAsync(dbGame);
                await ctrlGamesAfterReset.SaveChangesAsync();
            }
            else
            {
                if (dbGame.State != GameState.Finished)
                    dbGame.State = GameState.InProgress;

                using var ctrlGames = new GamesController();

                await ctrlGames.UpdateAsync(dbGame);
                await ctrlGames.SaveChangesAsync();
            }

            return dbGame;
        }
    }
}
