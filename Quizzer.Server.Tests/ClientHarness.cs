using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Quizzer.Client;
using Quizzer.Logic.Context;
using Quizzer.Logic.Sync;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// Ein WPF-Client ohne WPF: eigene lokale Datenbank, eigener Medienordner, derselbe
    /// <see cref="ClientSyncService"/> wie im Programm. Zwei davon spielen „PC" und „Laptop".
    /// </summary>
    internal sealed class ClientHarness : IAsyncDisposable
    {
        private ClientHarness(string connectionString, string mediaRoot, QuizzerApiClient api, MemoryTokenStore tokens)
        {
            ConnectionString = connectionString;
            MediaRoot = mediaRoot;
            Api = api;
            Tokens = tokens;
            Sync = new ClientSyncService(api, () => new SyncStore(connectionString), State, mediaRoot);
        }

        /// <summary>Was ein Neustart des Programms überlebt: Erneuerungsschlüssel und Abgleichszustand.</summary>
        public MemoryTokenStore Tokens { get; }

        public MemorySyncStateStore State { get; } = new();

        /// <summary>
        /// Wie <c>ServerSession.TryReconnectAsync</c>: ein neuer API-Client mit dem gespeicherten
        /// Erneuerungsschlüssel, ein neuer Abgleich auf demselben Zustand.
        /// </summary>
        public async Task<(bool Fortgesetzt, ClientSyncService Sync)> ReconnectAsync(WebApplicationFactory<Program> factory)
        {
            var api = new QuizzerApiClient(new Uri("https://localhost/api/v1/"), Tokens, handler: factory.Server.CreateHandler());
            var fortgesetzt = await api.TryResumeAsync();
            return (fortgesetzt, new ClientSyncService(api, () => new SyncStore(ConnectionString), State, MediaRoot));
        }

        public string ConnectionString { get; }

        public string MediaRoot { get; }

        public QuizzerApiClient Api { get; }

        public ClientSyncService Sync { get; }

        public static async Task<ClientHarness> CreateAsync(WebApplicationFactory<Program> factory, string name)
        {
            // AP14: die Migrationskette laeuft je Datenbank einmal im Lauf; eine zurueckgegebene wird nur geleert.
            var gebraucht = frei.TryPop(out var datenbank);
            datenbank ??= NeuerName(++angelegt);

            var builder = new SqlConnectionStringBuilder(ServerTestHost.ConnectionString)
            {
                InitialCatalog = datenbank,
            };

            await using (var context = new DataContext(builder.ConnectionString))
            {
                if (gebraucht)
                {
                    await LeerenAsync(context);
                }
                else
                {
                    await context.Database.EnsureDeletedAsync();
                    await context.Database.MigrateAsync();
                }
            }

            var media = Path.Combine(ServerTestHost.MediaRoot, "..", Path.GetFileName(ServerTestHost.MediaRoot) + "-client-" + name);
            Directory.CreateDirectory(media);

            var tokens = new MemoryTokenStore();
            var api = new QuizzerApiClient(new Uri("https://localhost/api/v1/"), tokens, handler: factory.Server.CreateHandler());
            return new ClientHarness(builder.ConnectionString, Path.GetFullPath(media), api, tokens);
        }

        /// <summary>
        /// <c>Quizzer_Client_1_Tests</c> zur Vorgabe <c>Quizzer_Server_Tests</c>. Der Name hängt an der Serverdatenbank: zwei Läufe zugleich,
        /// jeder mit seiner eigenen, kommen sich so auf einem SQL Server nicht in die Quere (M82).
        /// </summary>
        private static string NeuerName(int nummer)
        {
            var server = new SqlConnectionStringBuilder(ServerTestHost.ConnectionString).InitialCatalog;
            return $"{server[..^"_Tests".Length].Replace("Server", "Client")}_{nummer}_Tests";
        }

        // Ohne Sperre: die Tests laufen nacheinander (DoNotParallelize).
        private static readonly Stack<string> frei = new();
        private static int angelegt;

        /// <summary>Zweimal freigegeben stuende dieselbe Datenbank zweimal im Vorrat - zwei Rechner teilten sie sich.</summary>
        private bool freigegeben;

        /// <summary>Alle Tabellen des Modells leeren; das Schema und die Migrationshistorie bleiben.</summary>
        private static async Task LeerenAsync(DataContext context)
        {
            var tabellen = context.Model.GetEntityTypes()
                .Where(t => t.GetTableName() != null)
                .Select(t => $"[{t.GetSchema() ?? "dbo"}].[{t.GetTableName()}]")
                .Distinct()
                .ToList();

            var sql = string.Join("\n", tabellen.Select(t => $"ALTER TABLE {t} NOCHECK CONSTRAINT ALL;"))
                + "\n" + string.Join("\n", tabellen.Select(t => $"DELETE FROM {t};"))
                + "\n" + string.Join("\n", tabellen.Select(t => $"ALTER TABLE {t} WITH CHECK CHECK CONSTRAINT ALL;"));

            await context.Database.ExecuteSqlRawAsync(sql);
        }

        /// <summary>Ein Kontext auf die lokale Datenbank - so, wie die Controller im WPF schreiben.</summary>
        public DataContext Local() => new(ConnectionString);

        public async ValueTask DisposeAsync()
        {
            if (freigegeben)
                return;

            freigegeben = true;
            Api.Dispose();
            frei.Push(new SqlConnectionStringBuilder(ConnectionString).InitialCatalog);
            if (Directory.Exists(MediaRoot))
                Directory.Delete(MediaRoot, recursive: true);
            await Task.CompletedTask;
        }
    }
}
