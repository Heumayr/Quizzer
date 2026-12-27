using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Schrittbau;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Eine bestehende Frage in der Form, in der die KI Fragen kennt (M81) - der Rückweg zum <see cref="KiEntwurfUebersetzer"/>.
    /// Was der Entwurf nicht ausdrücken kann (Medien, Hinweise neben einer Liste), steht im Zusatz des
    /// <see cref="KiFragenstand"/>, damit die KI es nicht vermisst.
    /// </summary>
    public static class KiFragenleser
    {
        private const int MaxNotizen = 1000;

        /// <summary>Ein Minispiel hat keine Frage, die man prüfen könnte.</summary>
        public static bool Kennt(QuestionType typ) => typ != QuestionType.Minigame;

        /// <summary>Bei diesen Typen sind die Zeilen des Entwurfs die Schritte der Frage.</summary>
        internal static bool ZeilenSindSchritte(QuestionType typ) => typ
            is QuestionType.Default or QuestionType.Properties or QuestionType.MultipleChoice
            or QuestionType.Ordering or QuestionType.Matching or QuestionType.TrueFalse;

        public static KiFragenstand Lies(QuestionBase frage, string kennung = "frage")
        {
            ArgumentNullException.ThrowIfNull(frage);

            var zeilen = Zeilen(frage);
            var entwurf = new KiFrageEntwurf
            {
                Typ = frage.Typ,
                Fragetext = frage.QuestionText?.Trim() ?? string.Empty,
                Bezeichnung = frage.Designation?.Trim() ?? string.Empty,
                Kurz = frage.DesignationShort?.Trim() ?? string.Empty,
                Punkte = frage.Points,
                Schwierigkeit = (int)frage.Difficulty,
                Aufloesung = frage.Steps.Where(s => s.IsFinish).OrderBy(s => s.SequenceNumber).Select(Text).FirstOrDefault() ?? string.Empty,
                Notizen = Gekappt(frage.Notes, MaxNotizen),
            };

            if (ZeilenSindSchritte(frage.Typ))
                entwurf.Zeilen = zeilen.Select(z => Zeile(frage.Typ, z)).ToList();

            switch (frage)
            {
                case AppreciateQestion { ValueKind: AppreciateValueKind.Date } schaetzung:
                    entwurf.SollDatum = schaetzung.ExpectedDate?.ToString("yyyy-MM-dd");
                    break;
                case AppreciateQestion schaetzung:
                    entwurf.Sollwert = schaetzung.ExpectedValue;
                    entwurf.Einheit = schaetzung.Unit.ToString();
                    break;
                case TopListQuestion liste:
                    entwurf.Zeilen = Listenzeilen(liste.Entries);
                    break;
                case FreeTextQuestion freitext:
                    entwurf.Zeilen = Listenzeilen(freitext.AcceptedAnswers);
                    break;
                case RevealQuestion aufdecken:
                    entwurf.Aufdeckart = aufdecken.Mode.ToString();
                    entwurf.Stufen = zeilen.Count;
                    break;
            }

            return new KiFragenstand(kennung, entwurf, Zusatz(frage, zeilen));
        }

        /// <summary>Die Zeilen der Maske: alle Schritte außer Start und Abschluss, in der Folge, in der die Maske sie zeigt.</summary>
        /// <remarks>Die Schätzfrage hat keine Zeilen, und ihr Übersetzer schriebe beim Lesen schon eine Auflösung vor.</remarks>
        private static List<StepZeile> Zeilen(QuestionBase frage) => frage.Typ == QuestionType.Appreciate
            ? []
            : StepComposers.For(frage.Typ).Lies(frage).Zeilen.Where(z => !z.IstLeer).ToList();

        private static KiZeile Zeile(QuestionType typ, StepZeile zeile) => typ == QuestionType.Matching
            ? new KiZeile { Text = zeile.Partner.Trim(), Partner = Zeilentext(zeile) }
            : new KiZeile
            {
                Text = Zeilentext(zeile),
                Richtig = typ is QuestionType.MultipleChoice or QuestionType.TrueFalse && zeile.IstRichtig,
            };

        /// <summary>Was auf der Zeile steht. Trägt sie nur ein Medium, sagt es ein Platzhalter - sonst sähe die KI eine leere Antwort.</summary>
        internal static string Zeilentext(StepZeile zeile)
            => Text(zeile.Schritt) is { Length: > 0 } text ? text : zeile.HatMedium ? $"({zeile.Mediumtext} ohne Text)" : string.Empty;

        private static string Text(QuestionStepResource schritt)
            => (string.IsNullOrWhiteSpace(schritt.StepText) ? schritt.Designation : schritt.StepText)?.Trim() ?? string.Empty;

        private static List<KiZeile> Listenzeilen(string? text)
            => (text ?? string.Empty)
                .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(z => new KiZeile { Text = z, Richtig = false })
                .ToList();

        private static List<string>? Zusatz(QuestionBase frage, List<StepZeile> zeilen)
        {
            var zusatz = new List<string>();

            // Die Aufdeckschritte tragen als Bezeichnung nur eine Nummer, die Liedstufen nichts Lesbares.
            if (!ZeilenSindSchritte(frage.Typ))
                zusatz.AddRange(zeilen.Where(z => !string.IsNullOrWhiteSpace(z.Text)).Select((z, i) => $"Hinweis {i + 1} am Beamer: {z.Text.Trim()}"));

            zusatz.AddRange(zeilen.Select((z, i) => (z, i)).Where(p => p.z.HatMedium).Select(p => $"Zeile {p.i + 1} zeigt: {p.z.Mediumtext}"));

            if (frage.Steps.FirstOrDefault(s => s.IsFinish && s.HasResource) is { } abschluss)
                zusatz.Add($"Die Auflösung zeigt: {new StepZeile(abschluss).Mediumtext}");

            return zusatz.Count == 0 ? null : zusatz;
        }

        private static string Gekappt(string? text, int laenge)
            => text?.Trim() is not { } t ? string.Empty : t.Length <= laenge ? t : t[..laenge];
    }
}
