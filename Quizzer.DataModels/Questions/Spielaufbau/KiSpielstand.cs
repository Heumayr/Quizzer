using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Ki;
using System.Text;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>
    /// Das Spielfeld als Text für die KI (M81): je Zelle eine Zeile mit Kennung, Typ, Punkten, Frage und Lösung. Mitspieler
    /// kommen darin nicht vor - für den Aufbau braucht sie niemand.
    /// </summary>
    public static class KiSpielstand
    {
        /// <param name="fragen">Die Fragen samt Schritten - am Spiel selbst hängen sie ohne.</param>
        public static string Beschreibe(Game spiel, IReadOnlyDictionary<Guid, QuestionBase> fragen)
        {
            // Lieber jede Zelle kürzer als die letzten Spalten gar nicht.
            foreach (var laenge in (int[])[260, 160, 90])
            {
                if (Baue(spiel, fragen, laenge) is { Length: <= KiHilfeAnfrage.MaxStand } text)
                    return text;
            }

            var kurz = Baue(spiel, fragen, 40);
            return kurz.Length <= KiHilfeAnfrage.MaxStand ? kurz : kurz[..KiHilfeAnfrage.MaxStand];
        }

        private static string Baue(Game spiel, IReadOnlyDictionary<Guid, QuestionBase> fragen, int laenge)
        {
            var b = new StringBuilder();
            b.AppendLine($"Spiel „{Zeile(spiel.Designation, laenge)}“, {spiel.Width} Spalten und {spiel.Height} Zeilen.");

            foreach (var spalte in spiel.GameGridCoordinates.GroupBy(c => c.X).OrderBy(g => g.Key))
            {
                var kopf = SpielfeldFueller.Ueberschrift(spiel, spalte.Key);

                b.AppendLine();
                b.AppendLine($"Spalte {spalte.Key + 1}: {(kopf == null ? "ohne Überschrift" : $"„{kopf}“")}");

                foreach (var zelle in spalte.OrderBy(c => c.Y))
                    b.AppendLine(Zelle(zelle, zelle.QuestionBaseId is { } id ? fragen.GetValueOrDefault(id) ?? zelle.QuestionBase : null, laenge));
            }

            return b.ToString();
        }

        private static string Zelle(GameGridCoordinate zelle, QuestionBase? frage, int laenge)
        {
            var kennung = Zellkennung.Von(zelle) + (Zellentausch.IsLocked(zelle) ? " (gespielt)" : string.Empty);

            if (frage == null)
                return $"{kennung} | leer";

            var teile = new List<string> { kennung, frage.TypDisplayName, $"{frage.Points} Punkte, Stufe {(int)frage.Difficulty}" };

            if (zelle.SpecialRule != CellSpecialRule.None)
                teile.Add("mit Sonderregel");

            teile.Add($"Frage: {Zeile(string.IsNullOrWhiteSpace(frage.QuestionText) ? frage.Designation : frage.QuestionText, laenge)}");

            if (KiFragenleser.Kennt(frage.Typ))
            {
                var gelesen = KiFragenleser.Lies(frage).Frage;

                // Erst die Hinweise sagen, worum es bei „Welcher Film wird gesucht?“ geht.
                if (frage.Typ is QuestionType.Default or QuestionType.Properties && gelesen.Zeilen.Count > 0)
                    teile.Add("Hinweise: " + Zeile(string.Join("; ", gelesen.Zeilen.Select(z => z.Text)), laenge));

                if (Loesung(gelesen) is { Length: > 0 } loesung)
                    teile.Add($"Lösung: {Zeile(loesung, laenge)}");
            }

            return string.Join(" | ", teile);
        }

        /// <summary>Was zu wissen ist, in einer Zeile - bei Listen die Einträge, sonst die Auflösung.</summary>
        internal static string Loesung(KiFrageEntwurf e) => e.Typ switch
        {
            QuestionType.MultipleChoice => string.Join(", ", e.Zeilen.Where(z => z.Richtig).Select(z => z.Text)),
            QuestionType.TrueFalse => string.Join("; ", e.Zeilen.Select(z => $"{z.Text} ({(z.Richtig ? "wahr" : "falsch")})")),
            QuestionType.Ordering => string.Join(" < ", e.Zeilen.Select(z => z.Text)),
            QuestionType.Matching => string.Join("; ", e.Zeilen.Select(z => $"{z.Text} = {z.Partner}")),
            QuestionType.TopList => string.Join(", ", e.Zeilen.Select(z => z.Text.Split(Begriffsliste.Trenner)[0].Trim())),
            QuestionType.FreeText => e.Zeilen.FirstOrDefault()?.Text ?? e.Aufloesung,
            _ => e.Aufloesung,
        };

        private static string Zeile(string? text, int laenge)
        {
            var t = string.Join(' ', (text ?? string.Empty).Split((char[])['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            return t.Length <= laenge ? t : t[..laenge].TrimEnd() + " …";
        }
    }
}
