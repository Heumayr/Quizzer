using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;

namespace Quizzer.DataModels.Questions
{
    /// <summary>Was „Wo ist das?", „Lied erkennen", „Top 10" und „Freitext für alle" zum Spielen brauchen (M54).</summary>
    public static class NeueTypenChecks
    {
        public const string LocationImageMissing = "location-image-missing";
        public const string LocationTargetMissing = "location-target-missing";
        public const string SongFileMissing = "song-file-missing";
        public const string TopListTooShort = "top-list-too-short";
        public const string TopListAmbiguous = "top-list-ambiguous";
        public const string AcceptedAnswerMissing = "accepted-answer-missing";

        /// <summary>Darunter ist die Runde vorbei, bevor jeder einmal dran war.</summary>
        public const int MinListe = 3;

        public static IEnumerable<ValidationIssue> Content(QuestionBase frage)
            => frage switch
            {
                LocationQuestion ort => Ort(ort),
                SongQuestion lied => Lied(lied),
                TopListQuestion liste => Liste(liste),
                FreeTextQuestion freitext => Freitext(freitext),
                _ => [],
            };

        private static IEnumerable<ValidationIssue> Ort(LocationQuestion frage)
        {
            if (string.IsNullOrWhiteSpace(frage.ImageFileName))
                yield return Fehler(LocationImageMissing, "Es ist kein Bild hinterlegt, auf das getippt werden könnte.", nameof(frage.ImageFileName));

            if (frage.Ziel == null)
                yield return Fehler(LocationTargetMissing, "Das Ziel fehlt - bitte im Bild auf die richtige Stelle klicken.", nameof(frage.TargetX));
        }

        private static IEnumerable<ValidationIssue> Lied(SongQuestion frage)
        {
            if (string.IsNullOrWhiteSpace(Liedstufen.Lies(frage).Datei))
                yield return Fehler(SongFileMissing, "Es ist keine Tondatei hinterlegt.", nameof(frage.Steps));
        }

        private static IEnumerable<ValidationIssue> Liste(TopListQuestion frage)
        {
            var liste = Begriffsliste.Lies(frage.Entries);

            if (liste.Count < MinListe)
                yield return Fehler(TopListTooShort, $"Die Liste braucht mindestens {MinListe} Begriffe, eingetragen sind {liste.Count}.", nameof(frage.Entries));

            if (Begriffsliste.Doppelte(liste) is { Count: > 0 } doppelte)
                yield return Fehler(TopListAmbiguous, $"Doppelt in der Liste: {string.Join(", ", doppelte)}.", nameof(frage.Entries));
        }

        private static IEnumerable<ValidationIssue> Freitext(FreeTextQuestion frage)
        {
            if (Begriffsliste.Lies(frage.AcceptedAnswers).Count == 0)
                yield return Fehler(AcceptedAnswerMissing, "Es ist keine richtige Antwort hinterlegt.", nameof(frage.AcceptedAnswers));
        }

        private static ValidationIssue Fehler(string code, string text, string feld) => new(code, ValidationSeverity.Error, text, feld);
    }
}
