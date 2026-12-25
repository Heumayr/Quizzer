using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Logic.Demo;
using System.Windows.Input;

namespace Quizzer.Views.Demospiele
{
    /// <summary>
    /// Der Knopf „Demospiele anlegen …" in der Spieleliste (M66): „Alles einmal" und der Teamabend, geleitet von der
    /// angemeldeten Person. Beim ersten Lauf entstehen sie von selbst (<see cref="Demospielstart"/>); der Knopf legt weitere,
    /// frische an - auch nach dem Zurücksetzen oder wenn sie jemand gelöscht hat.
    /// </summary>
    /// <param name="neuLaden">Lädt die Spieleliste danach neu.</param>
    public sealed class DemospieleAnlage(Func<Task> neuLaden) : UcViewModelBase
    {
        internal const string Titel = "Demospiele";

        public ICommand AnlegenCommand => field ??= new AsyncRelayCommand(_ => AnlegenAsync());

        private async Task AnlegenAsync()
        {
            if (!UserPrompt.Confirm(
                    $"Zwei frische Spiele zum Durchprobieren anlegen?{Environment.NewLine}{Environment.NewLine}"
                    + $"„{DemoRundgang.Name}“ zeigt jeden Fragetyp, jedes Minispiel und jede Sonderregel, dazu Bild, Ton und Video. "
                    + $"Der „{DemoDataSeeder.TeamabendName}“ zeigt alles, was es nur mit Teams gibt. Mit den Spielen entstehen ihre Fragen "
                    + $"und bis zu sechs Mitspieler. Alles trägt „{DemoDataSeeder.Marke}“ im Namen.", Titel))
                return;

            var alles = await DemoRundgang.CreateAsync(Session.CurrentModeratorId);

            if (alles == null)
            {
                UserPrompt.Inform("Es wurde nichts angelegt: Die Beispielbilder, -töne und -videos lassen sich nicht in den Datenordner "
                    + $"schreiben.{Environment.NewLine}{Environment.NewLine}{Settings.ResourceRootFolder}", Titel);
                return;
            }

            var teams = await DemoDataSeeder.CreateTeamabendAsync(Session.CurrentModeratorId);

            await neuLaden();

            UserPrompt.Inform($"Angelegt: „{alles.Spiel.Designation}“ mit {alles.Fragen} Fragen und „{teams.Spiel.Designation}“ mit "
                + $"{teams.Fragen} Fragen.", Titel);
        }
    }
}
