using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Schrittbau;
using Quizzer.DataModels.Transfer.Ki;
using System.Globalization;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Schreibt einen überarbeiteten Entwurf auf die bestehende Frage (M81). Geändert wird an den vorhandenen Schritten, nicht
    /// neu gebaut: an ihnen hängen Bild und Ton, und <c>SaveWithStepsAsync</c> löscht jeden Schritt, dessen Id fehlt.
    /// </summary>
    public static class KiFragenschreiber
    {
        /// <summary>Großzügiger als beim Entwerfen: eine lange Zeile des Spielleiters darf nicht gekürzt zurückkommen.</summary>
        private const int MaxText = 2000;

        /// <summary>
        /// Der Entwurf, wie er übernommen würde: ohne Leerzeilen, und was die KI leer ließ, bleibt wie es war. Vorschau und
        /// Übernahme gehen beide hier durch, sonst zeigte die eine etwas anderes, als die andere schreibt.
        /// </summary>
        public static KiFrageEntwurf Ergaenze(KiFrageEntwurf alt, KiFrageEntwurf neu)
        {
            var zeilen = neu.Zeilen
                .Where(z => z != null && !string.IsNullOrWhiteSpace(z.Text))
                .Select(z => new KiZeile { Text = Kappe(z.Text), Richtig = z.Richtig && alt.Typ is QuestionType.MultipleChoice or QuestionType.TrueFalse, Partner = Oder(z.Partner, null) })
                .ToList();

            return new KiFrageEntwurf
            {
                Typ = alt.Typ,
                Fragetext = Oder(neu.Fragetext, alt.Fragetext)!,
                Bezeichnung = Oder(neu.Bezeichnung, alt.Bezeichnung)!,
                Kurz = Oder(neu.Kurz, alt.Kurz)!,
                Punkte = neu.Punkte == alt.Punkte ? alt.Punkte : Math.Clamp(neu.Punkte, 10, 5000),
                Schwierigkeit = Enum.IsDefined(typeof(Difficulty), neu.Schwierigkeit) ? neu.Schwierigkeit : alt.Schwierigkeit,
                Zeilen = zeilen.Count == 0 || !HatZeilen(alt.Typ) ? alt.Zeilen : zeilen,
                Aufloesung = Oder(neu.Aufloesung, alt.Aufloesung)!,
                Sollwert = neu.Sollwert is { } wert && double.IsFinite(wert) ? wert : alt.Sollwert,
                Einheit = Oder(neu.Einheit, alt.Einheit),
                SollDatum = Oder(neu.SollDatum, alt.SollDatum),
                Notizen = Kappe(neu.Notizen),
            };
        }

        /// <summary>Warum sich der ergänzte Entwurf nicht übernehmen lässt; <c>null</c>, wenn er geht.</summary>
        /// <remarks>Dieselben Regeln wie beim Entwerfen. Was ein Bild oder Lied trägt, hat dort kein Gegenstück - geändert wird nur Text.</remarks>
        public static string? Hindernis(KiFrageEntwurf entwurf)
            => entwurf.Typ is QuestionType.Reveal or QuestionType.Song or QuestionType.Location
                ? null
                : KiEntwurfUebersetzer.Baue(entwurf, Guid.Empty, _ => null, DateTime.Today) is { Frage: null } ergebnis ? ergebnis.Hinweise[^1] : null;

        /// <summary>Schreibt den ergänzten Entwurf in die Frage und liefert, was dabei auffiel. Danach gilt sie als ungeprüft.</summary>
        public static IReadOnlyList<string> Wende(QuestionBase frage, KiFrageEntwurf entwurf, DateTime heute)
        {
            var hinweise = new List<string>();
            var alt = KiFragenleser.Lies(frage).Frage;

            if (entwurf.Punkte != frage.Points)
            {
                frage.MinusPoints = frage.Points > 0 ? (int)Math.Round((double)frage.MinusPoints * entwurf.Punkte / frage.Points) : frage.MinusPoints;
                frage.Points = entwurf.Punkte;
            }

            frage.QuestionText = entwurf.Fragetext;
            frage.Designation = entwurf.Bezeichnung;
            frage.DesignationShort = entwurf.Kurz;
            frage.Difficulty = (Difficulty)entwurf.Schwierigkeit;

            var listeGeaendert = !alt.Zeilen.Select(z => z.Text).SequenceEqual(entwurf.Zeilen.Select(z => z.Text));

            if (frage is AppreciateQestion schaetzung)
                SchreibSollwert(schaetzung, entwurf);
            else if (frage is TopListQuestion liste && listeGeaendert)
                liste.Entries = Liste(entwurf);
            else if (frage is FreeTextQuestion freitext && listeGeaendert)
                freitext.AcceptedAnswers = Liste(entwurf);

            SchreibSchritte(frage, entwurf, alt.Aufloesung, hinweise);

            frage.Notes = Notizen(frage.Notes, entwurf.Notizen, heute);
            frage.KiUngeprueft = true;

            return hinweise;
        }

        /// <summary>Hält den Stand fest und liefert den Weg zurück - auf denselben Schritt-Objekten, samt denen, die wegfielen.</summary>
        public static Action Merke(QuestionBase frage)
        {
            var stand = frage.CloneWithoutReferences();
            var schritte = frage.Steps.Select(s => (Schritt: s, Stand: s.CloneWithoutReferences())).ToList();

            return () =>
            {
                (frage.QuestionText, frage.Designation, frage.DesignationShort) = (stand.QuestionText, stand.Designation, stand.DesignationShort);
                (frage.Points, frage.MinusPoints, frage.Difficulty) = (stand.Points, stand.MinusPoints, stand.Difficulty);
                (frage.Notes, frage.KiUngeprueft, frage.BuzzerMaxAllowedKeySelect) = (stand.Notes, stand.KiUngeprueft, stand.BuzzerMaxAllowedKeySelect);

                if (frage is AppreciateQestion s && stand is AppreciateQestion alt)
                    (s.ExpectedValue, s.ExpectedDate, s.Unit, s.ValueKind) = (alt.ExpectedValue, alt.ExpectedDate, alt.Unit, alt.ValueKind);
                else if (frage is TopListQuestion t && stand is TopListQuestion alteListe)
                    t.Entries = alteListe.Entries;
                else if (frage is FreeTextQuestion f && stand is FreeTextQuestion alterText)
                    f.AcceptedAnswers = alterText.AcceptedAnswers;

                foreach (var (schritt, alter) in schritte)
                {
                    (schritt.StepText, schritt.Designation, schritt.PartnerText) = (alter.StepText, alter.Designation, alter.PartnerText);
                    (schritt.IsResult, schritt.IsStart, schritt.IsFinish) = (alter.IsResult, alter.IsStart, alter.IsFinish);
                    (schritt.SequenceNumber, schritt.SolutionNumber) = (alter.SequenceNumber, alter.SolutionNumber);
                }

                frage.Steps.Clear();
                frage.Steps.AddRange(schritte.Select(p => p.Schritt));
            };
        }

        private static bool HatZeilen(QuestionType typ) => KiFragenleser.ZeilenSindSchritte(typ) || typ is QuestionType.TopList or QuestionType.FreeText;

        private static void SchreibSollwert(AppreciateQestion frage, KiFrageEntwurf entwurf)
        {
            if (DateTime.TryParseExact(entwurf.SollDatum, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var datum))
            {
                (frage.ValueKind, frage.Unit, frage.ExpectedDate) = (AppreciateValueKind.Date, AppreciateUnit.Datum, datum);
            }
            else if (entwurf.Sollwert is { } wert)
            {
                if (Enum.TryParse<AppreciateUnit>(entwurf.Einheit, ignoreCase: true, out var einheit) && einheit != AppreciateUnit.Datum)
                    (frage.Unit, frage.ValueKind) = (einheit, AppreciateUnits.Info(einheit).Kind);

                frage.ExpectedValue = wert;
            }
        }

        private static string Liste(KiFrageEntwurf entwurf) => string.Join(Environment.NewLine, entwurf.Zeilen.Select(z => z.Text));

        private static void SchreibSchritte(QuestionBase frage, KiFrageEntwurf entwurf, string alteAufloesung, List<string> hinweise)
        {
            var composer = StepComposers.For(frage.Typ);
            var bild = composer.Lies(frage);

            if (KiFragenleser.ZeilenSindSchritte(frage.Typ))
            {
                var zeilen = Zeilen(frage.Typ, bild.Zeilen.Where(z => !z.IstLeer).ToList(), entwurf.Zeilen, hinweise);
                bild.Zeilen.Clear();
                bild.Zeilen.AddRange(zeilen);
            }

            if (bild.Abschluss != null && entwurf.Aufloesung != alteAufloesung)
                bild.Abschluss.Text = entwurf.Aufloesung;

            composer.Schreib(frage, bild);
        }

        private static List<StepZeile> Zeilen(QuestionType typ, List<StepZeile> alte, List<KiZeile> neue, List<string> hinweise)
        {
            string Schluessel(StepZeile z) => typ == QuestionType.Matching ? z.Partner : KiFragenleser.Zeilentext(z);

            var zuordnung = Zeilenabgleich.Ordne(alte.Select(Schluessel).ToList(), neue.Select(z => z.Text).ToList());
            var ergebnis = new List<StepZeile>();

            for (var i = 0; i < neue.Count; i++)
            {
                var zeile = zuordnung[i] is { } a ? alte[a] : new StepZeile(new QuestionStepResource { Id = Guid.NewGuid() });
                var vorher = KiFragenleser.Zeilentext(zeile);
                var text = (typ == QuestionType.Matching ? neue[i].Partner : neue[i].Text) ?? string.Empty;

                // Nur Geändertes setzen: der Setter zieht sonst eine eigene Kurzform fürs Telefon mit.
                if (text != vorher)
                {
                    if (zeile.HatMedium)
                        hinweise.Add($"An „{text}“ hängt noch: {zeile.Mediumtext} zu „{vorher}“. Bitte prüfen, ob das noch passt.");

                    zeile.Text = text;
                }

                if (typ == QuestionType.Matching)
                    zeile.Partner = neue[i].Text;
                else if (typ is QuestionType.MultipleChoice or QuestionType.TrueFalse)
                    zeile.IstRichtig = neue[i].Richtig;

                ergebnis.Add(zeile);
            }

            foreach (var weg in alte.Where((_, a) => !zuordnung.Contains(a)))
            {
                if (string.IsNullOrWhiteSpace(weg.Text) && weg.HatMedium)
                    ergebnis.Add(weg); // Was die KI nicht sehen kann, darf sie nicht wegwerfen.
                else if (weg.HatMedium)
                    hinweise.Add($"Mit „{weg.Text}“ fällt auch weg: {weg.Mediumtext}.");
            }

            return ergebnis;
        }

        private static string Notizen(string? bisher, string neu, DateTime heute)
        {
            var vermerk = $"KI-Überarbeitung vom {heute:dd.MM.yyyy} - Fakten bitte prüfen.";
            var teile = new List<string>();

            if (!string.IsNullOrWhiteSpace(bisher))
                teile.Add(bisher.TrimEnd());

            if (bisher?.Contains(vermerk) != true)
                teile.Add(vermerk);

            // Manche Modelle geben die alten Notizen zurück statt nichts.
            if (neu.Length > 0 && bisher?.Contains(neu) != true)
                teile.Add(neu);

            return string.Join(Environment.NewLine, teile);
        }

        private static string? Oder(string? neu, string? alt) => string.IsNullOrWhiteSpace(neu) ? alt : Kappe(neu);

        private static string Kappe(string? text)
            => text?.Trim() is not { } t ? string.Empty : t.Length <= MaxText ? t : t[..MaxText];
    }
}
