using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Transfer.Ki;
using System.Globalization;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Macht aus einem KI-Entwurf (<see cref="KiFrageEntwurf"/>) eine Frage, wie sie der Editor
    /// öffnet (M31, 2026-10-23). <b>Gespeichert wird hier nichts</b> - der Entwurf landet
    /// ungespeichert im Editor, und erst der Spielleiter entscheidet.
    /// <para>
    /// Gebaut wie die Typenschau (<c>DemoDataSeeder</c>): dort erzeugt dieselbe Schrittfolge je
    /// Typ nachweislich spielbare Fragen. <b>Was die KI liefert, ist nicht vertrauenswürdig</b> -
    /// Längen werden gekappt, Zahlen begrenzt, Unmögliches wird zum Hinweis statt zur Frage.
    /// </para>
    /// <para>WPF-frei, damit jede Regel ohne Oberflächen-Thread prüfbar bleibt.</para>
    /// </summary>
    public static class KiEntwurfUebersetzer
    {
        public const int MaxFragetext = 600;
        public const int MaxZeile = 300;
        public const int MaxZeilen = 8;

        /// <summary>Für die Liste von „Top 10" (M54) - dort ist eine Zeile ein Platz.</summary>
        public const int MaxListenplaetze = 20;

        private static int MaxZeilenFuer(QuestionType typ) => typ == QuestionType.TopList ? MaxListenplaetze : MaxZeilen;

        /// <summary>Das Ergebnis: die Frage - oder <c>null</c> mit dem Grund, warum keine daraus wird.</summary>
        public sealed record Ergebnis(QuestionBase? Frage, IReadOnlyList<string> Hinweise)
        {
            /// <summary>Wo noch ein Bild hingehört (M77). Gesucht wird es vom Editor, wenn die Frage schon dasteht.</summary>
            public IReadOnlyList<Bildplatz> Bildplaetze { get; init; } = [];
        }

        /// <summary>Mehr Suchen auf einmal wären für einen Entwurf nur Wartezeit.</summary>
        public const int MaxBildplaetze = 10;

        private const int MaxSuchworte = 150;

        /// <param name="entwurf">Was die KI geliefert hat.</param>
        /// <param name="kategorieId">Die Kategorie, in die der Entwurf gehört (der Editor kann sie ändern).</param>
        /// <param name="bildDatei">
        /// Legt das mitgeschickte Bild mit diesem Index im Ressourcenordner ab und liefert den
        /// Dateinamen - <c>null</c>, wenn es das Bild nicht gibt.
        /// </param>
        /// <param name="heute">Für den Vermerk in den Notizen.</param>
        public static Ergebnis Baue(KiFrageEntwurf entwurf, Guid kategorieId, Func<int, string?> bildDatei, DateTime heute)
        {
            ArgumentNullException.ThrowIfNull(entwurf);

            var hinweise = new List<string>();
            var fragetext = Kappe(entwurf.Fragetext, MaxFragetext);

            if (fragetext.Length == 0)
                return new Ergebnis(null, ["Der Entwurf hat keinen Fragetext."]);

            var zeilen = entwurf.Zeilen
                .Where(z => z != null && !string.IsNullOrWhiteSpace(z.Text))
                .Take(MaxZeilenFuer(entwurf.Typ))
                .Select(z => new KiZeile { Text = Kappe(z.Text, MaxZeile), Richtig = z.Richtig, Partner = Kappe(z.Partner, MaxZeile), Bildsuche = Kappe(z.Bildsuche, MaxSuchworte) })
                .ToList();

            if (entwurf.Zeilen.Count > MaxZeilenFuer(entwurf.Typ))
                hinweise.Add($"Nur die ersten {MaxZeilenFuer(entwurf.Typ)} Zeilen übernommen.");

            var frage = Factory.CreateNewQuestion(entwurf.Typ);
            frage.Id = Guid.NewGuid();
            frage.CategoryId = kategorieId;
            frage.QuestionText = fragetext;
            frage.Designation = Kappe(string.IsNullOrWhiteSpace(entwurf.Bezeichnung) ? fragetext : entwurf.Bezeichnung, 100);
            frage.DesignationShort = Kappe(string.IsNullOrWhiteSpace(entwurf.Kurz) ? frage.Designation : entwurf.Kurz, 20);
            frage.Points = Math.Clamp(entwurf.Punkte, 10, 5000);
            frage.MinusPoints = frage.Points / 2;
            frage.Difficulty = Enum.IsDefined(typeof(Difficulty), entwurf.Schwierigkeit)
                ? (Difficulty)entwurf.Schwierigkeit
                : Difficulty.Level1;

            var aufloesung = Kappe(entwurf.Aufloesung, MaxZeile);
            var problem = entwurf.Typ switch
            {
                QuestionType.Default or QuestionType.Properties => Hinweisfrage(frage, zeilen, aufloesung, entwurf.BildIndex, bildDatei),
                QuestionType.MultipleChoice => MultipleChoice((MultipleChoiceQuestion)frage, zeilen, aufloesung),
                QuestionType.Appreciate => Schaetzfrage((AppreciateQestion)frage, entwurf, aufloesung),
                QuestionType.Reveal => Aufdeckfrage((RevealQuestion)frage, entwurf, aufloesung, bildDatei),
                QuestionType.Ordering => Reihenfolge(frage, zeilen),
                QuestionType.Matching => Zuordnung(frage, zeilen),
                QuestionType.TrueFalse => WahrFalsch(frage, zeilen),
                QuestionType.TopList => Top10((TopListQuestion)frage, zeilen, aufloesung),
                QuestionType.FreeText => Freitext((FreeTextQuestion)frage, zeilen, aufloesung),
                _ => $"Unbekannter Fragetyp {entwurf.Typ}.",
            };

            if (problem != null)
                return new Ergebnis(null, [.. hinweise, problem]);

            if (entwurf.BildIndex != null && entwurf.Typ is not (QuestionType.Default or QuestionType.Properties or QuestionType.Reveal))
                hinweise.Add("Das Bild wurde nicht übernommen - bei diesem Fragetyp hat es keinen festen Platz. Im Editor einem Schritt zuordnen.");

            frage.Notes = Notizen(entwurf, heute);
            frage.KiUngeprueft = true;

            if (frage.UseProportionalScoreReductionOnStep && Name<ScoreReductionMode>(entwurf.Punktekurve) is { } kurve)
                frage.ScoreReductionMode = kurve;

            return new Ergebnis(frage, hinweise) { Bildplaetze = Plaetze(frage, entwurf, zeilen) };
        }

        private static T? Name<T>(string? text) where T : struct, Enum
            => Enum.TryParse<T>(text?.Trim(), ignoreCase: true, out var wert) && Enum.IsDefined(wert) ? wert : null;

        /// <summary>
        /// Wohin die Bilder gehören, die der Entwurf wünscht. Wo ein mitgeschicktes Bild steht, wird keines gesucht. Legt an, was
        /// das Bild tragen soll (Hinweis, Abschluss); findet sich keines, räumt der Editor den leeren Schritt beim Speichern weg.
        /// </summary>
        private static List<Bildplatz> Plaetze(QuestionBase frage, KiFrageEntwurf entwurf, List<KiZeile> zeilen)
        {
            var plaetze = new List<Bildplatz>();
            var frageBild = Kappe(entwurf.Bildsuche, MaxSuchworte);
            var loesungsbild = Kappe(entwurf.Loesungsbild, MaxSuchworte);

            if (frage is RevealQuestion aufdecken)
            {
                if (frageBild.Length > 0 && aufdecken.ImageFileName.Length == 0)
                    plaetze.Add(new Bildplatz(null, "Aufdeckbild", frageBild));
            }
            else
            {
                var hatHinweise = frage.Typ is QuestionType.Default or QuestionType.Properties;

                if (frageBild.Length > 0 && (hatHinweise || frage.Typ == QuestionType.FreeText) && !frage.Steps.Any(s => !s.IsFinish))
                    frage.Steps.Add(Schritt(frage.Id, 10, string.Empty));

                // Zeile i ist Schritt i - nur bei der Zuordnung fallen Zeilen ohne Gegenstück weg.
                if (frage.Typ == QuestionType.Matching)
                    zeilen = zeilen.Where(z => !string.IsNullOrWhiteSpace(z.Partner)).ToList();

                var alsSchritt = frage.Typ is not (QuestionType.FreeText or QuestionType.TopList or QuestionType.Appreciate);
                var nummer = 0;

                foreach (var schritt in frage.Steps.Where(s => !s.IsFinish).OrderBy(s => s.SequenceNumber))
                {
                    var worte = alsSchritt ? zeilen.ElementAtOrDefault(nummer)?.Bildsuche ?? string.Empty : string.Empty;

                    if (worte.Length == 0 && nummer == 0 && (hatHinweise || frage.Typ == QuestionType.FreeText))
                        worte = frageBild;

                    nummer++;

                    if (worte.Length > 0 && schritt.ResourceTyp == ResourceType.None)
                        plaetze.Add(new Bildplatz(schritt.Id, $"{(hatHinweise || !alsSchritt ? "Hinweis" : "Antwort")} {nummer}", worte));
                }
            }

            if (loesungsbild.Length > 0 && QuestionTypeProfiles.For(frage.Typ).FinishShowsMedium)
            {
                var abschluss = frage.Steps.FirstOrDefault(s => s.IsFinish);

                if (abschluss == null)
                    frage.Steps.Add(abschluss = Schritt(frage.Id, 900, string.Empty, istAbschluss: true));

                // Vorne, damit die Grenze nicht gerade das Bild der Lösung wegschneidet.
                plaetze.Insert(0, new Bildplatz(abschluss.Id, "Auflösung", loesungsbild));
            }

            return plaetze.Take(MaxBildplaetze).ToList();
        }

        private static string? Hinweisfrage(QuestionBase frage, List<KiZeile> zeilen, string aufloesung, int? bildIndex, Func<int, string?> bildDatei)
        {
            if (aufloesung.Length == 0)
                return "Der Entwurf hat keine Auflösung.";

            for (var i = 0; i < zeilen.Count; i++)
                frage.Steps.Add(Schritt(frage.Id, (i + 1) * 10, zeilen[i].Text));

            if (bildIndex is { } index && bildDatei(index) is { } datei)
            {
                // Das Bild gehört an den ersten Hinweis - sonst stünde es erst mit der Lösung da.
                if (frage.Steps.Count == 0)
                    frage.Steps.Add(Schritt(frage.Id, 10, string.Empty));

                MitBild(frage.Steps[0], datei);
            }

            frage.Steps.Add(Schritt(frage.Id, 900, aufloesung, istLoesung: true, istAbschluss: true));
            return null;
        }

        private static string? MultipleChoice(MultipleChoiceQuestion frage, List<KiZeile> zeilen, string aufloesung)
        {
            if (zeilen.Count < 2)
                return "Multiple Choice braucht mindestens zwei Antworten.";

            if (!zeilen.Any(z => z.Richtig))
                return "Multiple Choice: keine Antwort ist als richtig markiert.";

            if (zeilen.All(z => z.Richtig))
                return "Multiple Choice: alle Antworten sind als richtig markiert.";

            frage.ShowTextOnKeySelect = true;
            frage.BuzzerMaxAllowedKeySelect = zeilen.Count(z => z.Richtig);

            for (var i = 0; i < zeilen.Count; i++)
                frage.Steps.Add(Schritt(frage.Id, (i + 1) * 10, zeilen[i].Text, istLoesung: zeilen[i].Richtig));

            // Kein IsResult am Abschluss - er zählte sonst als weitere Lösung (siehe Typenschau).
            frage.Steps.Add(Schritt(frage.Id, 900, aufloesung, istAbschluss: true));
            return null;
        }

        private static string? Schaetzfrage(AppreciateQestion frage, KiFrageEntwurf entwurf, string aufloesung)
        {
            if (!string.IsNullOrWhiteSpace(entwurf.SollDatum))
            {
                if (!DateTime.TryParseExact(entwurf.SollDatum.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var datum))
                    return $"Schätzfrage: „{entwurf.SollDatum}\" ist kein Datum (yyyy-MM-dd).";

                frage.ValueKind = AppreciateValueKind.Date;
                frage.Unit = AppreciateUnit.Datum;
                frage.ExpectedDate = datum;
            }
            else if (entwurf.Sollwert is { } wert && double.IsFinite(wert))
            {
                var einheit = Enum.TryParse<AppreciateUnit>(entwurf.Einheit?.Trim(), ignoreCase: true, out var e) && e != AppreciateUnit.Datum
                    ? e
                    : AppreciateUnit.Stueck;

                frage.Unit = einheit;
                frage.ValueKind = AppreciateUnits.Info(einheit).Kind;
                frage.ExpectedValue = wert;
            }
            else
            {
                return "Schätzfrage ohne Sollwert und ohne Datum.";
            }

            frage.Steps.Add(Schritt(frage.Id, 900,
                aufloesung.Length > 0 ? aufloesung : AppreciateEvaluator.DescribeExpected(frage),
                istLoesung: true, istAbschluss: true));
            return null;
        }

        private static string? Aufdeckfrage(RevealQuestion frage, KiFrageEntwurf entwurf, string aufloesung, Func<int, string?> bildDatei)
        {
            var datei = entwurf.BildIndex is { } index ? bildDatei(index) : null;

            if (datei == null && string.IsNullOrWhiteSpace(entwurf.Bildsuche))
                return "Eine Aufdeckfrage braucht ein Bild - keines mitgeschickt oder angegeben.";

            if (aufloesung.Length == 0)
                return "Der Entwurf hat keine Auflösung.";

            frage.Mode = Name<RevealMode>(entwurf.Aufdeckart) ?? RevealMode.Areas;
            frage.ImageFileName = datei ?? string.Empty;

            var schritte = Math.Clamp(entwurf.Stufen ?? 6, 3, 9);

            if (frage.Mode == RevealMode.Areas)
            {
                // Ein Raster, im Aufdeck-Editor änderbar. Ohne Wunsch wie die Typenschau: 3 × 2.
                var (spalten, reihen) = schritte switch { <= 4 => (2, 2), <= 6 => (3, 2), <= 8 => (4, 2), _ => (3, 3) };
                var flaechen = new List<RevealArea>();

                for (var zeile = 0; zeile < reihen; zeile++)
                    for (var spalte = 0; spalte < spalten; spalte++)
                        flaechen.Add(new RevealArea(spalte / (double)spalten, zeile / (double)reihen, 1.0 / spalten, 1.0 / reihen));

                frage.AreasJson = RevealAreas.ToJson(flaechen);
                schritte = RevealAreas.Schrittzahl(flaechen);
            }

            for (var i = 0; i < schritte; i++)
            {
                var schritt = Schritt(frage.Id, (i + 1) * 10, string.Empty);
                schritt.Designation = $"Aufdecken {i + 1}";
                frage.Steps.Add(schritt);
            }

            frage.Steps.Add(Schritt(frage.Id, 900, aufloesung, istAbschluss: true));
            return null;
        }

        private static string? Reihenfolge(QuestionBase frage, List<KiZeile> zeilen)
        {
            if (zeilen.Count < 3)
                return "Eine Reihenfolge braucht mindestens drei Elemente.";

            frage.MinusPoints = 0;
            frage.ShowTextOnKeySelect = true;

            for (var i = 0; i < zeilen.Count; i++)
            {
                var schritt = Schritt(frage.Id, (i + 1) * 10, zeilen[i].Text);
                schritt.SolutionNumber = i + 1;
                frage.Steps.Add(schritt);
            }

            frage.BuzzerMaxAllowedKeySelect = zeilen.Count;
            return null;
        }

        private static string? Zuordnung(QuestionBase frage, List<KiZeile> zeilen)
        {
            var paare = zeilen.Where(z => !string.IsNullOrWhiteSpace(z.Partner)).ToList();

            if (paare.Count < 3)
                return "Eine Zuordnung braucht mindestens drei Paare mit Gegenstück.";

            frage.MinusPoints = 0;
            frage.ShowTextOnKeySelect = true;

            for (var i = 0; i < paare.Count; i++)
            {
                // Wie im Spiel: rechts (StepText) das Gegenstück, links (PartnerText) der Begriff.
                var schritt = Schritt(frage.Id, (i + 1) * 10, paare[i].Partner!);
                schritt.PartnerText = paare[i].Text;
                schritt.SolutionNumber = i + 1;
                frage.Steps.Add(schritt);
            }

            frage.BuzzerMaxAllowedKeySelect = paare.Count;
            return null;
        }

        private static string? WahrFalsch(QuestionBase frage, List<KiZeile> zeilen)
        {
            if (zeilen.Count < 2)
                return "Wahr oder falsch braucht mindestens zwei Aussagen.";

            frage.MinusPoints = 0;
            frage.ShowTextOnKeySelect = true;

            for (var i = 0; i < zeilen.Count; i++)
                frage.Steps.Add(Schritt(frage.Id, (i + 1) * 10, zeilen[i].Text, istLoesung: zeilen[i].Richtig));

            frage.BuzzerMaxAllowedKeySelect = zeilen.Count;
            return null;
        }

        private static string? Top10(TopListQuestion frage, List<KiZeile> zeilen, string aufloesung)
        {
            if (zeilen.Count < NeueTypenChecks.MinListe)
                return $"„Top 10“ braucht mindestens {NeueTypenChecks.MinListe} Begriffe.";

            frage.MinusPoints = 0;
            frage.Entries = string.Join(Environment.NewLine, zeilen.Select(z => z.Text));
            SchreibAbschluss(frage, aufloesung);
            return null;
        }

        private static string? Freitext(FreeTextQuestion frage, List<KiZeile> zeilen, string aufloesung)
        {
            // Ohne eigene Liste ist die Auflösung die Antwort - als Satz („Wien, weil …") taugte sie nicht zum Vergleichen.
            if (zeilen.Count == 0)
                return "„Freitext für alle“ braucht mindestens eine zulässige Antwort.";

            frage.AcceptedAnswers = string.Join(Environment.NewLine, zeilen.Select(z => z.Text));
            SchreibAbschluss(frage, aufloesung);
            return null;
        }

        /// <summary>Die Lösung zeigt der Abschluss dieser Typen von selbst - ein Text ist Zugabe.</summary>
        private static void SchreibAbschluss(QuestionBase frage, string aufloesung)
        {
            if (aufloesung.Length > 0)
                frage.Steps.Add(Schritt(frage.Id, 900, aufloesung, istAbschluss: true));
        }

        /// <summary>
        /// Der Vermerk für den Spielleiter: dass es ein Entwurf ist, was zu prüfen ist, woher er kommt.
        /// </summary>
        private static string Notizen(KiFrageEntwurf entwurf, DateTime heute)
        {
            var teile = new List<string> { $"KI-Entwurf vom {heute:dd.MM.yyyy} - Fakten bitte prüfen." };

            if (!string.IsNullOrWhiteSpace(entwurf.Notizen))
                teile.Add(Kappe(entwurf.Notizen, 1000));

            var quellen = entwurf.Quellen.Where(q => !string.IsNullOrWhiteSpace(q)).Select(q => Kappe(q, 300)).Distinct().Take(10).ToList();
            if (quellen.Count > 0)
                teile.Add("Quellen: " + string.Join(", ", quellen));

            if (Kappe(entwurf.Artikel, MaxSuchworte) is { Length: > 0 } artikel)
                teile.Add(Quellenlinks.Artikelzeile(artikel));

            if (Kappe(entwurf.Videosuche, MaxSuchworte) is { Length: > 0 } video)
                teile.Add(Quellenlinks.Videozeile(video));

            return string.Join(Environment.NewLine, teile);
        }

        private static QuestionStepResource Schritt(Guid frageId, int nummer, string text,
            bool istStart = false, bool istLoesung = false, bool istAbschluss = false)
            => new()
            {
                Id = Guid.NewGuid(),
                QuestionBaseId = frageId,
                SequenceNumber = nummer,
                Designation = text.Length <= 40 ? text : text[..40],
                StepText = text,
                IsStart = istStart,
                IsResult = istLoesung,
                IsFinish = istAbschluss,
            };

        private static QuestionStepResource MitBild(QuestionStepResource schritt, string datei)
        {
            schritt.ResourceFileName = datei;
            schritt.ResourceTyp = ResourceType.Image;
            return schritt;
        }

        private static string Kappe(string? text, int laenge)
        {
            var t = (text ?? string.Empty).Trim();
            return t.Length <= laenge ? t : t[..laenge].TrimEnd();
        }
    }
}
