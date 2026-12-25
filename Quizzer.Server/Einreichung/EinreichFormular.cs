using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.DataModels.Transfer.Ki;
using System.Globalization;

namespace Quizzer.Server.Einreichung
{
    /// <summary>
    /// Was in den Feldern der Einreichseite steht (M51, Nr. 14): lesen, prüfen, in einen Entwurf verwandeln.
    /// Nach einem Fehler füllt es die Seite wieder - deshalb bleiben hier die Texte, wie sie eingegeben wurden.
    /// </summary>
    public sealed class EinreichFormular
    {
        /// <summary>Eine Fragenart der Seite.</summary>
        /// <param name="Schluessel">Steht in der Adresse (<c>?art=</c>).</param>
        /// <param name="MinZeilen">So viele ausgefüllte Zeilen braucht die Art.</param>
        /// <param name="Zeilen">So viele Zeilen zeigt die Seite.</param>
        public sealed record Art(string Schluessel, string Name, QuestionType Typ, int MinZeilen, int Zeilen);

        public static readonly IReadOnlyList<Art> Arten =
        [
            new("frage", "Frage mit Antwort", QuestionType.Default, 0, 4),
            new("auswahl", "Multiple Choice", QuestionType.MultipleChoice, 2, 6),
            new("wahr", "Wahr oder falsch", QuestionType.TrueFalse, 2, 6),
            new("zahl", "Schätzfrage", QuestionType.Appreciate, 0, 0),
            new("text", "Freitext für alle", QuestionType.FreeText, 1, 4),
            new("top10", "Top 10", QuestionType.TopList, 3, 12),
            new("reihenfolge", "Reihenfolge", QuestionType.Ordering, 3, 8),
            new("bild", "Bilderrätsel", QuestionType.Reveal, 0, 0),
        ];

        private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

        internal const int MaxFragetext = KiEntwurfUebersetzer.MaxFragetext;

        internal const int MaxZeile = KiEntwurfUebersetzer.MaxZeile;

        private const int MaxQuelle = 300;

        private const int MaxThema = 60;

        public required Art Frageart { get; init; }

        public string Name { get; init; } = string.Empty;

        public string Fragetext { get; init; } = string.Empty;

        public string Antwort { get; init; } = string.Empty;

        public string Thema { get; init; } = string.Empty;

        public string Quelle { get; init; } = string.Empty;

        public string Schwierigkeit { get; init; } = "1";

        public string Wert { get; init; } = string.Empty;

        public string Einheit { get; init; } = nameof(AppreciateUnit.Stueck);

        public string Datum { get; init; } = string.Empty;

        /// <summary>Text und Markierung je Zeile; Markierung ist <c>ja</c>, <c>nein</c> oder leer.</summary>
        public IReadOnlyList<(string Text, string Markierung)> Zeilen { get; init; } = [];

        /// <summary>Ob es für diese Art ein Bildfeld gibt.</summary>
        public bool NimmtBild => Frageart.Typ is QuestionType.Default or QuestionType.Reveal;

        public static Art ArtZu(string? schluessel) => Arten.FirstOrDefault(a => a.Schluessel == schluessel) ?? Arten[0];

        public static EinreichFormular Leer(Art art) => new()
        {
            Frageart = art,
            Zeilen = Enumerable.Repeat((string.Empty, string.Empty), art.Zeilen).ToList(),
        };

        public static EinreichFormular Lies(IFormCollection felder)
        {
            var art = ArtZu(Feld(felder, "art"));

            return new EinreichFormular
            {
                Frageart = art,
                Name = Feld(felder, "name"),
                Fragetext = Feld(felder, "frage"),
                Antwort = Feld(felder, "antwort"),
                Thema = Feld(felder, "thema"),
                Quelle = Feld(felder, "quelle"),
                Schwierigkeit = Feld(felder, "schwierigkeit"),
                Wert = Feld(felder, "wert"),
                Einheit = Feld(felder, "einheit"),
                Datum = Feld(felder, "datum"),
                Zeilen = Enumerable.Range(1, art.Zeilen).Select(i => (Feld(felder, $"zeile{i}"), Feld(felder, $"marke{i}"))).ToList(),
            };
        }

        /// <summary>Der Entwurf - oder <c>null</c> und in <paramref name="fehler"/>, was zu ändern ist.</summary>
        public KiFrageEntwurf? Pruefe(bool mitBild, List<string> fehler)
        {
            Laenge(fehler, "Dein Name", Name, EinreichGrenzen.MaxName, pflicht: true);
            Laenge(fehler, "Die Frage", Fragetext, KiEntwurfUebersetzer.MaxFragetext, pflicht: true);
            Laenge(fehler, "Die Antwort", Antwort, KiEntwurfUebersetzer.MaxZeile, pflicht: Frageart.Typ is QuestionType.Default or QuestionType.Reveal);
            Laenge(fehler, "Das Thema", Thema, MaxThema);
            Laenge(fehler, "Die Quelle", Quelle, MaxQuelle);

            var entwurf = new KiFrageEntwurf
            {
                Typ = Frageart.Typ,
                Fragetext = Fragetext,
                Aufloesung = Antwort,
                Schwierigkeit = Schwierigkeit switch { "2" => 2, "3" => 3, _ => 1 },
                BildIndex = mitBild ? 0 : null,
                Notizen = Thema.Length > 0 ? $"Thema: {Thema}" : string.Empty,
                Quellen = Quelle.Length > 0 ? [Quelle] : [],
            };

            PruefeZeilen(entwurf, fehler);

            if (Frageart.Typ == QuestionType.Appreciate)
                PruefeSchaetzwert(entwurf, fehler);

            if (Frageart.Typ == QuestionType.Reveal && !mitBild)
                fehler.Add("Ein Bilderrätsel braucht ein Bild.");

            return fehler.Count == 0 ? entwurf : null;
        }

        private void PruefeZeilen(KiFrageEntwurf entwurf, List<string> fehler)
        {
            var belegt = Zeilen.Where(z => z.Text.Length > 0).ToList();

            if (belegt.Count < Frageart.MinZeilen)
                fehler.Add($"Bitte mindestens {Frageart.MinZeilen} Zeilen ausfüllen.");

            if (belegt.Any(z => z.Text.Length > KiEntwurfUebersetzer.MaxZeile))
                fehler.Add($"Eine Zeile darf höchstens {KiEntwurfUebersetzer.MaxZeile} Zeichen haben.");

            if (belegt.Select(z => z.Text).Distinct(StringComparer.CurrentCultureIgnoreCase).Count() < belegt.Count)
                fehler.Add("Zwei Zeilen sind gleich.");

            entwurf.Zeilen = belegt.Select(z => new KiZeile { Text = z.Text, Richtig = z.Markierung == "ja" }).ToList();

            if (Frageart.Typ == QuestionType.TrueFalse && belegt.Any(z => z.Markierung is not ("ja" or "nein")))
                fehler.Add("Bitte bei jeder Aussage „wahr“ oder „falsch“ wählen.");

            if (Frageart.Typ != QuestionType.MultipleChoice || belegt.Count < Frageart.MinZeilen)
                return;

            var richtige = entwurf.Zeilen.Where(z => z.Richtig).Select(z => z.Text).ToList();

            if (richtige.Count == 0)
                fehler.Add("Bitte mindestens eine Antwort als richtig ankreuzen.");
            else if (richtige.Count == belegt.Count)
                fehler.Add("Mindestens eine Antwort muss falsch sein.");
            else if (Antwort.Length == 0)
                entwurf.Aufloesung = string.Join(", ", richtige);
        }

        private void PruefeSchaetzwert(KiFrageEntwurf entwurf, List<string> fehler)
        {
            if (Wert.Length > 0 == Datum.Length > 0)
            {
                fehler.Add("Bitte entweder eine Zahl oder ein Datum als richtigen Wert angeben.");
                return;
            }

            if (Datum.Length > 0)
            {
                if (DateTime.TryParseExact(Datum, ["yyyy-MM-dd", "d.M.yyyy"], Deutsch, DateTimeStyles.None, out var tag))
                    entwurf.SollDatum = tag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                else
                    fehler.Add("Das Datum ist nicht lesbar. Beispiel: 09.11.1989");
                return;
            }

            // Kein Tausendertrennzeichen: „1.000" hieße für die einen tausend, für andere eins.
            if (double.TryParse(Wert, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, Deutsch, out var zahl) && double.IsFinite(zahl))
                entwurf.Sollwert = zahl;
            else
                fehler.Add("Die Zahl ist nicht lesbar. Bitte ohne Punkte und ohne Einheit schreiben, etwa 1000 oder 3,5.");

            if (Enum.TryParse<AppreciateUnit>(Einheit, out var einheit) && Enum.IsDefined(einheit) && einheit != AppreciateUnit.Datum)
                entwurf.Einheit = einheit.ToString();
            else
                fehler.Add("Bitte eine Einheit aus der Liste wählen.");
        }

        private static void Laenge(List<string> fehler, string was, string text, int max, bool pflicht = false)
        {
            if (pflicht && text.Length == 0)
                fehler.Add($"{was} fehlt.");
            else if (text.Length > max)
                fehler.Add($"{was} darf höchstens {max} Zeichen haben.");
        }

        /// <summary>Ein Feld ohne Steuerzeichen; Zeilenumbrüche werden zu Leerzeichen, sie haben im Spiel keinen Platz.</summary>
        private static string Feld(IFormCollection felder, string name)
        {
            var text = felder[name].FirstOrDefault() ?? string.Empty;
            return string.Join(' ', new string(text.Select(z => char.IsControl(z) ? ' ' : z).ToArray())
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
