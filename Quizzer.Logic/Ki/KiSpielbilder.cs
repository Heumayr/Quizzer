using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Bilder;

namespace Quizzer.Logic.Ki
{
    /// <summary>
    /// Holt die Bilder zu den Fragen eines ganzen Spiels und hängt sie ohne offenen Editor an ihre Stelle (M80). Eine Portion nach der
    /// anderen: Wikimedia bittet darum.
    /// </summary>
    /// <param name="sammlung">Woher die Bilder kommen.</param>
    /// <param name="lege">Legt ein geladenes Bild ab und liefert den Dateinamen für die Frage.</param>
    /// <param name="istMeldung">Fehler beim Ablegen, die nur dieses eine Bild kosten.</param>
    public sealed class KiSpielbilder(IBildersammlung sammlung, Func<Bildtreffer, Bilddaten, Task<string>> lege, Func<Exception, bool> istMeldung) : IDisposable
    {
        /// <summary>Eine Frage und die Stellen, die ein Bild bekommen sollen.</summary>
        /// <param name="BildNoetig">Ohne Bild an der Frage ist sie nicht zu gebrauchen.</param>
        public sealed record Auftrag(KiSpielzelle Zelle, IReadOnlyList<Bildplatz> Plaetze, bool BildNoetig);

        internal const string OhneBild = "Die Frage braucht ein Bild, und es war keines zu finden.";

        private readonly SemaphoreSlim reihe = new(1, 1);
        private readonly CancellationTokenSource aus = new();

        /// <summary>Ab jetzt ohne Bilder: der Spielleiter will nicht warten, oder Wikimedia ist nicht zu erreichen.</summary>
        public bool Aus => aus.IsCancellationRequested;

        /// <summary>Warum die Bildersuche von selbst aufgehört hat; <c>null</c>, solange sie läuft.</summary>
        public string? Ausfall { get; private set; }

        public void SchalteAus() => aus.Cancel();

        /// <summary>Ob nach dem Bild gefragt wird („Welches Bauwerk ist das?") - nur bei diesen Typen hat es einen Platz an der Frage.</summary>
        internal static bool FragtNachBild(KiFrageEntwurf entwurf)
            => entwurf.Typ == QuestionType.Reveal
                || entwurf.Typ is QuestionType.Default or QuestionType.Properties or QuestionType.FreeText && !string.IsNullOrWhiteSpace(entwurf.Bildsuche);

        internal async Task HoleAsync(IReadOnlyList<Auftrag> auftraege, CancellationToken ct)
        {
            using var ende = CancellationTokenSource.CreateLinkedTokenSource(ct, aus.Token);

            try
            {
                await reihe.WaitAsync(ct);

                try
                {
                    var funde = await FindeAsync(auftraege, ende.Token);

                    foreach (var auftrag in auftraege)
                        await BebildereAsync(auftrag, funde, ende.Token);
                }
                finally
                {
                    reihe.Release();
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // Bilder abgestellt - die Fragen bleiben.
            }
            finally
            {
                foreach (var offen in auftraege.Where(a => a.Zelle.Stand == KiZellenstand.SuchtBilder))
                    SchliesseAb(offen, []);
            }
        }

        private async Task<IReadOnlyDictionary<string, Bildtreffer>> FindeAsync(IReadOnlyList<Auftrag> auftraege, CancellationToken ct)
        {
            try
            {
                return await sammlung.FindeAlleAsync(auftraege.SelectMany(a => a.Plaetze).Select(p => p.Suchworte).Distinct().ToList(), ct);
            }
            catch (KiFehler e)
            {
                Ausfall = e.Message;
                SchalteAus();
                return new Dictionary<string, Bildtreffer>();
            }
        }

        private async Task BebildereAsync(Auftrag auftrag, IReadOnlyDictionary<string, Bildtreffer> funde, CancellationToken ct)
        {
            var frage = auftrag.Zelle.Frage!;
            var plaetze = auftrag.Plaetze;
            var gesetzt = new List<GesetztesBild>();

            // Ein Bild an nur einer der Antworten verriete, dass sie etwas Besonderes ist: alle oder keines.
            var antworten = Antwortplaetze(frage, plaetze);
            var ohneAntworten = antworten.Count > 0
                && (antworten.Any(p => !funde.ContainsKey(p.Suchworte)) || antworten.Count < frage.Steps.Count(s => !s.IsFinish));

            foreach (var platz in plaetze.Where(p => !ohneAntworten || !antworten.Contains(p)))
            {
                if (funde.TryGetValue(platz.Suchworte, out var treffer) && await LadeAsync(treffer, ct) is { } datei)
                    gesetzt.Add(new GesetztesBild(platz, treffer, datei));
            }

            if (antworten.Any(p => gesetzt.All(g => g.Platz != p)))
                gesetzt.RemoveAll(g => antworten.Contains(g.Platz));

            foreach (var bild in gesetzt)
                Setze(frage, bild);

            SchliesseAb(auftrag, gesetzt);
        }

        private static List<Bildplatz> Antwortplaetze(QuestionBase frage, IReadOnlyList<Bildplatz> plaetze)
        {
            if (frage.Typ is not (QuestionType.MultipleChoice or QuestionType.Ordering or QuestionType.Matching))
                return [];

            var antworten = frage.Steps.Where(s => !s.IsFinish).Select(s => (Guid?)s.Id).ToHashSet();
            return plaetze.Where(p => p.SchrittId != null && antworten.Contains(p.SchrittId)).ToList();
        }

        /// <summary>Ein Bild, das nicht kommt oder sich nicht lesen lässt, kostet nur seine Stelle.</summary>
        private async Task<string?> LadeAsync(Bildtreffer treffer, CancellationToken ct)
        {
            try
            {
                return await lege(treffer, await sammlung.VorschauAsync(treffer, ct));
            }
            catch (Exception e) when (e is KiFehler || istMeldung(e))
            {
                return null;
            }
        }

        private static void Setze(QuestionBase frage, GesetztesBild bild)
        {
            if (bild.Platz.SchrittId == null)
            {
                if (frage is RevealQuestion aufdecken)
                    aufdecken.ImageFileName = bild.Datei;
            }
            else if (frage.Steps.FirstOrDefault(s => s.Id == bild.Platz.SchrittId) is { } schritt)
            {
                schritt.ResourceFileName = bild.Datei;
                schritt.ResourceTyp = ResourceType.Image;
            }

            frage.Notes = string.Join(Environment.NewLine, new[] { frage.Notes, Quellenlinks.Bildnachweis + bild.Treffer.Nachweis }.Where(t => !string.IsNullOrEmpty(t)));
        }

        private static void SchliesseAb(Auftrag auftrag, List<GesetztesBild> bilder)
        {
            var frage = auftrag.Zelle.Frage!;
            var abschluss = frage.Steps.FirstOrDefault(s => s.IsFinish)?.Id;

            if (auftrag.BildNoetig && bilder.All(b => b.Platz.SchrittId != null && b.Platz.SchrittId == abschluss))
            {
                auftrag.Zelle.Leere(OhneBild);
                return;
            }

            RaeumeLeereSchritte(frage);

            var fehlend = auftrag.Plaetze.Count - bilder.Count;
            auftrag.Zelle.Fertig(bilder, fehlend switch
            {
                0 => string.Empty,
                1 => "Ein Bild war nicht zu finden.",
                _ => $"{fehlend} Bilder waren nicht zu finden.",
            });
        }

        /// <summary>Schritte, die nur ein Bild tragen sollten und keines bekommen haben, stünden im Spiel als leerer Bildschirm.</summary>
        internal static void RaeumeLeereSchritte(QuestionBase frage)
        {
            if (frage is not RevealQuestion)
                frage.Steps.RemoveAll(s => s.ResourceTyp == ResourceType.None && string.IsNullOrWhiteSpace(s.StepText));
        }

        public void Dispose()
        {
            aus.Dispose();
            reihe.Dispose();
        }
    }
}
