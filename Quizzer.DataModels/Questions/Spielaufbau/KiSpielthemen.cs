using Quizzer.DataModels.Transfer.Ki;
using System.Text.RegularExpressions;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>Ein Thema wird eine Spalte.</summary>
    /// <param name="Titel">Die Überschrift, zugleich der Name der Kategorie.</param>
    /// <param name="Hinweis">Was nur die KI erfährt („nur die Neunziger").</param>
    public sealed record KiSpielthema(string Titel, string Hinweis = "");

    /// <summary>Die Themen eines Spiels als Text im Eingabefeld (M80): lesen, schreiben, von der KI ergänzen lassen.</summary>
    public static partial class KiSpielthemen
    {
        /// <summary>Bis zu so vielen Themen füllt ein Vorschlag auf - die übliche Breite eines Spielfelds.</summary>
        public const int Vorgabezahl = 5;

        private const int MaxTitel = 60;
        private const int MaxHinweis = 300;

        [GeneratedRegex(@"^[-*•–]\s+")]
        private static partial Regex Strich();

        [GeneratedRegex(@"^\d{1,2}[.)]\s+")]
        private static partial Regex Nummer();

        /// <summary>
        /// Je Zeile ein Thema; was nach einem Doppelpunkt steht, ist der Hinweis an die KI. Eine einzige Zeile mit Kommas ist
        /// eine Aufzählung. Doppelte fallen weg.
        /// </summary>
        public static IReadOnlyList<KiSpielthema> Lies(string? text)
        {
            var zeilen = (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (zeilen is [var einzige] && !einzige.Contains(':'))
                zeilen = einzige.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            zeilen = [.. zeilen.Select(z => Strich().Replace(z, string.Empty))];

            // Nur eine durchgezählte Liste ist eine - „1. FC Köln" allein ist ein Thema.
            if (zeilen.Length > 1 && zeilen.All(z => Nummer().IsMatch(z)))
                zeilen = [.. zeilen.Select(z => Nummer().Replace(z, string.Empty))];

            return zeilen
                .Select(z => z.IndexOf(':') is var i and > 0 ? (Titel: z[..i], Hinweis: z[(i + 1)..]) : (Titel: z.Trim(':'), Hinweis: string.Empty))
                .Select(t => new KiSpielthema(KiSpielplan.Kappe(t.Titel, MaxTitel), KiSpielplan.Kappe(t.Hinweis, MaxHinweis)))
                .Where(t => t.Titel.Length > 0)
                .DistinctBy(t => t.Titel, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static string Schreibe(IEnumerable<KiSpielthema> themen)
            => string.Join(Environment.NewLine, themen.Select(t => t.Hinweis.Length == 0 ? t.Titel : $"{t.Titel}: {t.Hinweis}"));

        /// <summary>Die Bitte um weitere Themen: auf <see cref="Vorgabezahl"/> auffüllen, darüber eines dazu.</summary>
        public static KiHilfeAnfrage Anfrage(KiSpielauftrag auftrag) => new()
        {
            Art = KiHilfeArt.Themen,
            Anweisung = auftrag.Wuensche.Trim().Length == 0 ? "Ein Quizabend für eine gemischte Runde." : auftrag.Wuensche.Trim(),
            Stand = Schreibe(auftrag.Themen),
            Anzahl = Math.Max(1, Vorgabezahl - auftrag.Themen.Count),
        };

        /// <summary>Hängt die Vorschläge an. Was schon dasteht, bleibt, wie es ist - auch gegen einen gleichnamigen Vorschlag.</summary>
        public static string Ergaenze(string? text, IEnumerable<KiThema> vorschlaege)
        {
            // Ein Doppelpunkt im Namen teilte die Zeile an der falschen Stelle.
            var neue = vorschlaege.Select(v => new KiSpielthema(
                KiSpielplan.Kappe(v.Name.Replace(": ", " – ").Replace(':', '–'), MaxTitel),
                KiSpielplan.Kappe(v.Beschreibung.ReplaceLineEndings(" "), MaxHinweis)));

            return Schreibe(Lies(text).Concat(neue).Where(t => t.Titel.Length > 0)
                .DistinctBy(t => t.Titel, StringComparer.CurrentCultureIgnoreCase).Take(KiSpielplan.MaxThemen));
        }
    }
}
