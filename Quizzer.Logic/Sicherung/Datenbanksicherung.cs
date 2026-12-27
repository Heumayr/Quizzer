using Microsoft.Data.SqlClient;
using Quizzer.DataModels;
using Quizzer.Logic.Context;

namespace Quizzer.Logic.Sicherung
{
    /// <summary>
    /// Sichert die lokale Spieldatenbank und holt eine Sicherung zurueck (M82). Vorher lag der ganze Bestand in genau einer Datei,
    /// und jede neue Programmfassung baute sie beim Start um.
    /// </summary>
    public static class Datenbanksicherung
    {
        private const int SekundenHoechstens = 300;

        /// <summary>
        /// Nur LocalDB: sie laeuft als Prozess des Benutzers und schreibt in dessen Ordner. Ein anderer SQL Server schriebe auf
        /// seine eigene Platte - dort sichert man mit seinen Werkzeugen.
        /// </summary>
        public static bool IstMoeglich
        {
            get
            {
                try
                {
                    var server = new SqlConnectionStringBuilder(Settings.ConnectionString).DataSource;

                    return server.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
                        || DatabaseInitializer.IstAusdruecklichErlaubterTestServer(server);
                }
                catch (ArgumentException)
                {
                    return false;
                }
            }
        }

        private static string Datenbank => new SqlConnectionStringBuilder(Settings.ConnectionString).InitialCatalog;

        /// <summary>Die Sicherungen der eingestellten Datenbank, neueste zuerst.</summary>
        public static IReadOnlyList<Sicherungsdatei> Vorhandene() => IstMoeglich ? Sicherungsablage.Vorhandene(Datenbank) : [];

        /// <summary>Legt die Sicherung des Tages an, falls es heute noch keine gibt. Wirft nie: ein Fehler steht im Protokoll.</summary>
        public static void TaeglichWennNoetig()
        {
            try
            {
                if (IstMoeglich && Sicherungsablage.TaeglicheFaellig(Datenbank, DateTime.Now))
                    Anlegen(Sicherungsanlass.Taeglich);
            }
            catch (Exception ex)
            {
                Fehlerprotokoll.Schreibe("Sicherung", ex);
            }
        }

        /// <summary>
        /// Sichert im laufenden Betrieb. Die Datei bekommt ihren Namen erst, wenn sie vollstaendig und nachgelesen ist - eine
        /// abgebrochene Sicherung steht nie in der Auswahl.
        /// </summary>
        public static Sicherungsdatei Anlegen(Sicherungsanlass anlass)
        {
            var zeitpunkt = DateTime.Now;
            var ziel = Sicherungsablage.PfadFuer(Datenbank, anlass, zeitpunkt);
            var entwurf = ziel + ".teil";

            Directory.CreateDirectory(Sicherungsablage.Ordner);

            using (var verbindung = AmServer())
            {
                Ausfuehren(verbindung, "BACKUP DATABASE @datenbank TO DISK = @pfad WITH COPY_ONLY, INIT, CHECKSUM", entwurf);
                Nachlesen(verbindung, entwurf);
            }

            File.Move(entwurf, ziel, overwrite: true);
            Sicherungsablage.Aufraeumen(Datenbank);

            return new Sicherungsdatei(ziel, zeitpunkt, anlass, new FileInfo(ziel).Length);
        }

        /// <summary>
        /// Ersetzt die Datenbank durch die Sicherung; den jetzigen Stand sichert vorher der Aufrufer. Danach muss das Programm neu
        /// starten: offene Controller halten Zeilen, die es nicht mehr gibt, und eine aeltere Sicherung braucht noch Migrationen.
        /// </summary>
        public static void Zurueckholen(Sicherungsdatei sicherung)
        {
            SqlConnection.ClearAllPools();

            using var verbindung = AmServer();

            // Scheitert das Zurueckholen erst mittendrin, ist auch der jetzige Stand hin - also vorher ganz lesen.
            Nachlesen(verbindung, sicherung.Pfad);
            var ziele = Dateiziele(verbindung, sicherung.Pfad);

            Zugriff(verbindung, "SINGLE_USER WITH ROLLBACK IMMEDIATE");

            try
            {
                var verschieben = string.Concat(ziele.Select((_, i) => $", MOVE @name{i} TO @ort{i}"));
                var parameter = ziele.SelectMany((z, i) => new[] { new SqlParameter($"@name{i}", z.Name), new SqlParameter($"@ort{i}", z.Ort) });

                Ausfuehren(verbindung, "RESTORE DATABASE @datenbank FROM DISK = @pfad WITH REPLACE, CHECKSUM" + verschieben, sicherung.Pfad, [.. parameter]);
            }
            finally
            {
                Zugriff(verbindung, "MULTI_USER");
            }
        }

        /// <summary>
        /// Wohin die Dateien aus der Sicherung gehoeren: dorthin, wo die Datenbank hier liegt. In der Sicherung stehen die Pfade
        /// des Rechners, auf dem sie entstand - auf einem neuen Rechner gibt es die nicht.
        /// </summary>
        private static List<(string Name, string Ort)> Dateiziele(SqlConnection verbindung, string pfad)
        {
            using var inhalt = Befehl(verbindung, "RESTORE FILELISTONLY FROM DISK = @pfad", pfad);
            var dateien = new List<(string Name, string Art)>();

            using (var leser = inhalt.ExecuteReader())
            {
                while (leser.Read())
                    dateien.Add(((string)leser["LogicalName"], (string)leser["Type"]));
            }

            return [.. dateien.Select(d => (d.Name, Ort(verbindung, d.Art)))];
        }

        private static string Ort(SqlConnection verbindung, string art)
        {
            using var befehl = Befehl(verbindung, """
                SELECT ISNULL(
                    (SELECT TOP 1 physical_name FROM sys.master_files WHERE database_id = DB_ID(@datenbank) AND type = @art),
                    CONVERT(nvarchar(260), SERVERPROPERTY(CASE @art WHEN 1 THEN 'InstanceDefaultLogPath' ELSE 'InstanceDefaultDataPath' END))
                        + @datenbank + CASE @art WHEN 1 THEN '_log.ldf' ELSE '.mdf' END)
                """, string.Empty);
            befehl.Parameters.AddWithValue("@art", art == "L" ? 1 : 0);

            return (string)befehl.ExecuteScalar();
        }

        private static void Nachlesen(SqlConnection verbindung, string pfad)
            => Ausfuehren(verbindung, "RESTORE VERIFYONLY FROM DISK = @pfad WITH CHECKSUM", pfad);

        /// <summary>
        /// Wirft die uebrigen Verbindungen hinaus oder laesst sie wieder zu. Eine Datenbank, die fehlt oder halb zurueckgeholt ist,
        /// hat keine und nimmt den Befehl nicht an.
        /// </summary>
        private static void Zugriff(SqlConnection verbindung, string art)
            => Ausfuehren(verbindung, $"""
                IF EXISTS (SELECT 1 FROM sys.databases WHERE name = @datenbank AND state_desc = 'ONLINE')
                BEGIN
                    DECLARE @befehl nvarchar(max) = N'ALTER DATABASE ' + QUOTENAME(@datenbank) + N' SET {art}';
                    EXEC (@befehl);
                END
                """, string.Empty);

        private static SqlConnection AmServer()
        {
            var verbindung = new SqlConnection(DatabaseInitializer.WithDatabase(Settings.ConnectionString, "master"));
            verbindung.Open();
            return verbindung;
        }

        private static void Ausfuehren(SqlConnection verbindung, string sql, string pfad, params SqlParameter[] weitere)
        {
            using var befehl = Befehl(verbindung, sql, pfad);
            befehl.Parameters.AddRange(weitere);
            befehl.ExecuteNonQuery();
        }

        private static SqlCommand Befehl(SqlConnection verbindung, string sql, string pfad)
        {
            var befehl = new SqlCommand(sql, verbindung) { CommandTimeout = SekundenHoechstens };
            befehl.Parameters.AddWithValue("@datenbank", Datenbank);
            befehl.Parameters.AddWithValue("@pfad", pfad);
            return befehl;
        }
    }
}
