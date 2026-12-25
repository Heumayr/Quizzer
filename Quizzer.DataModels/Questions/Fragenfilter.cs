using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using System.Globalization;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Welche Fragen eine Liste zeigt: Suchtext, Kategorie, Typ, Schwierigkeit, „nie gespielt" und „ungeprüft". Eine leere
    /// Angabe schränkt nicht ein, mehrere gelten zugleich. Benutzt von der Fragenliste und der Auswahl für eine Zelle.
    /// </summary>
    public sealed record Fragenfilter
    {
        private static readonly CompareInfo Vergleich = CultureInfo.GetCultureInfo("de-DE").CompareInfo;

        public string Text { get; init; } = string.Empty;

        /// <summary>Mehrere Ids, weil zwei Kategorien gleich heißen können - gewählt wird der Name.</summary>
        public IReadOnlyCollection<Guid> Kategorien { get; init; } = [];

        public QuestionType? Typ { get; init; }

        public Difficulty? Schwierigkeit { get; init; }

        /// <summary>Verlangt <see cref="QuestionBase.Statistik"/> - wer sie nicht lädt, sieht jede Frage als nie gespielt.</summary>
        public bool NurNieGespielte { get; init; }

        public bool NurUngepruefte { get; init; }

        public bool Passt(QuestionBase frage)
            => (Kategorien.Count == 0 || Kategorien.Contains(frage.CategoryId))
               && (Typ == null || frage.Typ == Typ)
               && (Schwierigkeit == null || frage.Difficulty == Schwierigkeit)
               && (!NurNieGespielte || frage.Statistik.Gespielt == 0)
               && (!NurUngepruefte || frage.KiUngeprueft)
               && PasstText(frage);

        /// <summary>Jedes Wort muss vorkommen, egal wo und in welcher Reihenfolge. Die Antworten sind in den Listen nicht geladen.</summary>
        private bool PasstText(QuestionBase frage)
            => Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).All(wort =>
                Enthaelt(frage.Designation, wort)
                || Enthaelt(frage.DesignationShort, wort)
                || Enthaelt(frage.QuestionText, wort)
                || Enthaelt(frage.Notes, wort)
                || Enthaelt(frage.Category?.Designation, wort));

        private static bool Enthaelt(string? text, string wort)
            => !string.IsNullOrEmpty(text) && Vergleich.IndexOf(text, wort, CompareOptions.IgnoreCase) >= 0;
    }
}
