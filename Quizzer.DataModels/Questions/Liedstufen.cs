using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// „Lied erkennen" (M54): die Stufen einer Frage, gelesen aus ihren Schritten und wieder hineingeschrieben. Jede Stufe
    /// beginnt an derselben Stelle der Datei und spielt länger.
    /// </summary>
    public sealed record Liedstufen(string Datei, int StartMs, IReadOnlyList<int> LaengenMs)
    {
        public static IReadOnlyList<int> Vorgabe { get; } = [1000, 3000, 10000];

        public const int MaxStufen = 8;

        public static Liedstufen Lies(QuestionBase frage)
        {
            var stufen = Schritte(frage).Where(s => s.ResourceTyp == ResourceType.Audio).ToList();

            if (stufen.Count == 0)
                return new Liedstufen(string.Empty, 0, Vorgabe);

            var laengen = stufen.Select(s => s.MediaEndMs - s.MediaStartMs).Where(ms => ms > 0).ToList();

            return new Liedstufen(stufen[0].ResourceFileName, stufen[0].MediaStartMs, laengen.Count > 0 ? laengen : Vorgabe);
        }

        /// <summary>„1 / 3 / 10" in Sekunden; <c>null</c>, wenn nichts Brauchbares dasteht. Sortiert - jede Stufe spielt länger.</summary>
        public static IReadOnlyList<int>? LiesLaengen(string? text)
        {
            var laengen = (text ?? string.Empty)
                .Split(['/', ';', ' ', '-', '–'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => Medienausschnitt.TryLies(t, out var ms) ? ms : 0)
                .ToList();

            return laengen.Count is 0 or > MaxStufen || laengen.Any(ms => ms <= 0) ? null : laengen.Distinct().Order().ToList();
        }

        public string LaengenText => string.Join(" / ", LaengenMs.Select(ms => $"{ms / 1000.0:0.###}"));

        /// <summary>
        /// Bringt die Schritte auf diese Stufen. Vorhandene bleiben dieselben Objekte - <c>SaveWithStepsAsync</c> löscht jeden,
        /// dessen Id fehlt, samt eigenem Text.
        /// </summary>
        public IReadOnlyList<QuestionStepResource> WendeAn(IReadOnlyList<QuestionStepResource> vorhanden)
        {
            var schritte = new List<QuestionStepResource>();

            for (var i = 0; i < LaengenMs.Count; i++)
            {
                var schritt = i < vorhanden.Count ? vorhanden[i] : new QuestionStepResource { Id = Guid.NewGuid() };

                schritt.ResourceFileName = Datei;
                schritt.ResourceTyp = string.IsNullOrWhiteSpace(Datei) ? ResourceType.None : ResourceType.Audio;
                schritt.MediaStartMs = StartMs;
                schritt.MediaEndMs = StartMs + LaengenMs[i];
                schritt.StepText = schritt.Designation = Stufentext(i);
                schritte.Add(schritt);
            }

            return schritte;
        }

        private string Stufentext(int index)
        {
            var sekunden = LaengenMs[index] / 1000.0;
            var einheit = LaengenMs[index] == 1000 ? "Sekunde" : "Sekunden";

            return $"Stufe {index + 1}: {sekunden:0.#} {einheit}";
        }

        private static IEnumerable<QuestionStepResource> Schritte(QuestionBase frage)
            => frage.Steps.Where(s => !s.IsStart && !s.IsFinish).OrderBy(s => s.SequenceNumber);
    }
}
