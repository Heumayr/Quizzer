using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.DataModels.Questions
{
    /// <summary>Eine Änderung für die Vorschau. Leer heißt: gab es vorher nicht, gibt es nachher nicht mehr.</summary>
    public sealed record KiFragenaenderung(string Feld, string Vorher, string Nachher);

    /// <summary>Was ein überarbeiteter Entwurf an einer Frage ändert (M81), in Worten für den Spielleiter.</summary>
    public static class KiFragenvergleich
    {
        public static IReadOnlyList<KiFragenaenderung> Vergleiche(KiFrageEntwurf alt, KiFrageEntwurf neu)
        {
            var liste = new List<KiFragenaenderung>();

            void Feld(string name, string? vorher, string? nachher)
            {
                if (!string.Equals(vorher ?? string.Empty, nachher ?? string.Empty, StringComparison.Ordinal))
                    liste.Add(new(name, vorher ?? string.Empty, nachher ?? string.Empty));
            }

            Feld("Frage", alt.Fragetext, neu.Fragetext);
            Zeilen(alt, neu, liste);
            Feld("Richtiger Wert", Sollwert(alt), Sollwert(neu));
            Feld("Auflösung", alt.Aufloesung, neu.Aufloesung);
            Feld("Punkte", alt.Punkte.ToString(), neu.Punkte.ToString());
            Feld("Schwierigkeit", $"Stufe {alt.Schwierigkeit}", $"Stufe {neu.Schwierigkeit}");
            Feld("Bezeichnung", alt.Bezeichnung, neu.Bezeichnung);
            Feld("Kurzbezeichnung", alt.Kurz, neu.Kurz);

            return liste;
        }

        private static void Zeilen(KiFrageEntwurf alt, KiFrageEntwurf neu, List<KiFragenaenderung> liste)
        {
            var vorher = alt.Zeilen.Select(z => Zeile(alt.Typ, z)).ToList();
            var nachher = neu.Zeilen.Select(z => Zeile(neu.Typ, z)).ToList();
            var zuordnung = Zeilenabgleich.Ordne(alt.Zeilen.Select(z => z.Text).ToList(), neu.Zeilen.Select(z => z.Text).ToList());
            var name = Zeilenname(alt.Typ);

            for (var i = 0; i < nachher.Count; i++)
            {
                var bisher = zuordnung[i] is { } a ? vorher[a] : string.Empty;

                if (bisher != nachher[i])
                    liste.Add(new($"{name} {i + 1}", bisher, nachher[i]));
            }

            for (var a = 0; a < vorher.Count; a++)
                if (!zuordnung.Contains(a))
                    liste.Add(new($"{name} {a + 1}", vorher[a], string.Empty));

            var folge = zuordnung.OfType<int>().ToList();

            if (!folge.SequenceEqual(folge.Order()))
                liste.Add(new("Reihenfolge", string.Join(" · ", vorher), string.Join(" · ", nachher)));
        }

        internal static string Zeilenname(QuestionType typ) => typ switch
        {
            QuestionType.MultipleChoice => "Antwort",
            QuestionType.TrueFalse => "Aussage",
            QuestionType.Ordering or QuestionType.TopList => "Platz",
            QuestionType.Matching => "Paar",
            QuestionType.FreeText => "Zulässige Antwort",
            _ => "Hinweis",
        };

        private static string Zeile(QuestionType typ, KiZeile z) => typ switch
        {
            QuestionType.MultipleChoice => z.Richtig ? $"{z.Text} (richtig)" : z.Text,
            QuestionType.TrueFalse => $"{z.Text} ({(z.Richtig ? "wahr" : "falsch")})",
            QuestionType.Matching => $"{z.Text} ↔ {z.Partner}",
            _ => z.Text,
        };

        private static string Sollwert(KiFrageEntwurf e)
        {
            if (e.Typ != QuestionType.Appreciate)
                return string.Empty;

            if (DateTime.TryParseExact(e.SollDatum, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var datum))
                return datum.ToString("dd.MM.yyyy");

            return $"{e.Sollwert} {(Enum.TryParse<AppreciateUnit>(e.Einheit, ignoreCase: true, out var einheit) ? AppreciateUnits.Info(einheit).Symbol : e.Einheit)}".Trim();
        }
    }
}
