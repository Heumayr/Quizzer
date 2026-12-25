using Microsoft.Data.SqlClient;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Logic.Demo;
using Quizzer.Server;
using System.Windows;

namespace Quizzer.Views.Demospiele
{
    /// <summary>
    /// Stößt beim Programmstart die <see cref="Demospielpflege"/> an und sagt im Startfenster, was dabei entstand (M69).
    /// </summary>
    public sealed class Demospielstart : UcViewModelBase
    {
        public string Hinweis
        {
            get;
            private set
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HinweisVisibility));
            }
        } = string.Empty;

        public Visibility HinweisVisibility => Hinweis.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Unter diesem Namen merken sich die Einstellungen den Demostand; im Servermodus hat jedes Konto seine Datenbank.</summary>
        internal static string Datenbank
        {
            get
            {
                var verbindung = new SqlConnectionStringBuilder(Settings.ConnectionString);
                return $"{verbindung.DataSource}|{verbindung.InitialCatalog}";
            }
        }

        internal Task PflegeAsync()
            => Auftrag(ServerSession.IsActive, ServerSession.IsAdmin, ServerSession.ServerWasReset, Session.CurrentModeratorId) is { } auftrag
                ? PflegeAsync(auftrag)
                : Task.CompletedTask;

        /// <summary>
        /// Wer was darf. Ohne Server darf das Programm anlegen. Am Server legt nur der Admin an, und nur wenn der Server nie
        /// zurückgesetzt wurde: danach soll die Datenbank leer bleiben. Wer kein Admin ist, bekommt nur die eigenen Demospiele
        /// erweitert.
        /// </summary>
        /// <param name="zurueckgesetzt"><c>null</c> heißt unbekannt, etwa ohne Verbindung - dann geschieht nichts.</param>
        internal static Demospielpflege.Auftrag? Auftrag(bool amServer, bool admin, bool? zurueckgesetzt, Guid? leiter)
        {
            if (leiter == null || (amServer && zurueckgesetzt == null))
                return null;

            return amServer
                ? new(leiter, DarfAnlegen: admin && zurueckgesetzt == false, NurGeleitetVon: admin ? null : leiter)
                : new(leiter, DarfAnlegen: true);
        }

        /// <summary>Scheitert es, startet das Programm trotzdem; der nächste Start versucht es wieder.</summary>
        internal async Task PflegeAsync(Demospielpflege.Auftrag auftrag)
        {
            try
            {
                var datenbank = Datenbank;
                var stand = UserSettings.Load().Demostand?.GetValueOrDefault(datenbank) ?? 0;

                // Bilder und Töne werden gerechnet - nicht auf dem Oberflächen-Thread.
                var ergebnis = await Task.Run(() => Demospielpflege.PflegeAsync(auftrag with { Stand = stand }));

                if (ergebnis.Stand != stand)
                    UserSettings.SaveDemostand(datenbank, ergebnis.Stand);

                Hinweis = Text(ergebnis);
            }
            catch (Exception ex)
            {
                Hinweis = $"Die Demospiele ließen sich nicht anlegen oder erweitern: {ex.Message}";
            }
        }

        private static string Text(Demospielpflege.Ergebnis ergebnis)
        {
            var saetze = new List<string>();

            if (ergebnis.Neu.Count > 0)
                saetze.Add($"Zum Ausprobieren unter „Spiele“ angelegt: {Namen(ergebnis.Neu)}.");

            if (ergebnis.Erweitert.Count > 0)
                saetze.Add($"Um Neues erweitert: {Namen(ergebnis.Erweitert)}.");

            return string.Join(" ", saetze);
        }

        private static string Namen(IEnumerable<string> namen) => string.Join(" und ", namen.Select(n => $"„{n}“"));
    }
}
