using Quizzer.DataModels;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Quizzer.Logic.Sicherung
{
    /// <summary>Warum eine Sicherung entstand. Der Name steht im Dateinamen - nur anhaengen, nie umbenennen.</summary>
    public enum Sicherungsanlass
    {
        Taeglich,
        VorAktualisierung,
        VonHand,
        VorZurueckholen,
    }

    /// <summary>Eine Sicherung, wie sie im Ordner liegt.</summary>
    public sealed record Sicherungsdatei(string Pfad, DateTime Zeitpunkt, Sicherungsanlass Anlass, long Bytes);

    /// <summary>
    /// Wo die Sicherungen der lokalen Datenbank liegen, wie sie heissen und welche bleiben (M82). Alles Wissen steht im Dateinamen:
    /// so braucht es keine Liste daneben, die nach einem Kopieren nicht mehr stimmt.
    /// </summary>
    public static partial class Sicherungsablage
    {
        /// <summary>
        /// Im Benutzerordner und nicht unter ProgramData: „Daten von diesem Rechner entfernen" leert ProgramData und laesst die
        /// Spieldatenbank ausdruecklich stehen - dann bleiben auch ihre Sicherungen.
        /// </summary>
        public static string Ordner => Path.Combine(UserSettings.Folder, "Sicherungen");

        private const string Zeitformat = "yyyy-MM-dd-HHmmss";

        [GeneratedRegex(@"^(?<datenbank>.+)-(?<zeit>\d{4}-\d{2}-\d{2}-\d{6})-(?<anlass>[A-Za-z]+)\.bak$")]
        private static partial Regex Muster();

        /// <summary>Wie viele je Anlass bleiben. Von Hand angelegte raeumt das Programm nie weg.</summary>
        private static int Aufbewahrt(Sicherungsanlass anlass) => anlass switch
        {
            Sicherungsanlass.Taeglich => 10,
            Sicherungsanlass.VorAktualisierung => 5,
            Sicherungsanlass.VorZurueckholen => 3,
            _ => int.MaxValue,
        };

        internal static string PfadFuer(string datenbank, Sicherungsanlass anlass, DateTime zeitpunkt)
            => Path.Combine(Ordner, $"{AlsDateiname(datenbank)}-{zeitpunkt.ToString(Zeitformat, CultureInfo.InvariantCulture)}-{anlass}.bak");

        /// <summary>Die Sicherungen genau dieser Datenbank, neueste zuerst. Fremde Dateien im Ordner bleiben unbeachtet.</summary>
        public static IReadOnlyList<Sicherungsdatei> Vorhandene(string datenbank)
        {
            if (!Directory.Exists(Ordner))
                return [];

            return [.. Directory.GetFiles(Ordner, "*.bak")
                .Select(pfad => Lies(pfad, datenbank))
                .OfType<Sicherungsdatei>()
                .OrderByDescending(d => d.Zeitpunkt)];
        }

        private static Sicherungsdatei? Lies(string pfad, string datenbank)
        {
            var treffer = Muster().Match(Path.GetFileName(pfad));

            if (!treffer.Success
                || !string.Equals(treffer.Groups["datenbank"].Value, AlsDateiname(datenbank), StringComparison.OrdinalIgnoreCase)
                || !Enum.TryParse<Sicherungsanlass>(treffer.Groups["anlass"].Value, out var anlass)
                || !DateTime.TryParseExact(treffer.Groups["zeit"].Value, Zeitformat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var zeit))
                return null;

            return new Sicherungsdatei(pfad, zeit, anlass, new FileInfo(pfad).Length);
        }

        /// <summary>Ob heute noch keine Sicherung entstand - gleich aus welchem Anlass.</summary>
        internal static bool TaeglicheFaellig(string datenbank, DateTime jetzt)
            => Vorhandene(datenbank).FirstOrDefault() is not { } letzte || letzte.Zeitpunkt.Date != jetzt.Date;

        /// <summary>Loescht je Anlass die aeltesten ueber der Grenze. Eine gesperrte Datei bleibt bis zum naechsten Mal.</summary>
        internal static void Aufraeumen(string datenbank)
        {
            var ueberzaehlig = Vorhandene(datenbank)
                .GroupBy(d => d.Anlass)
                .SelectMany(gruppe => gruppe.Skip(Aufbewahrt(gruppe.Key)));

            foreach (var datei in ueberzaehlig)
            {
                try
                {
                    File.Delete(datei.Pfad);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Fehlerprotokoll.Schreibe("Sicherung", ex);
                }
            }
        }

        private static string AlsDateiname(string datenbank)
            => string.Concat(datenbank.Select(z => Path.GetInvalidFileNameChars().Contains(z) ? '_' : z));
    }
}
