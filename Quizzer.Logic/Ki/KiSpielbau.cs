using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.Logic.Ki
{
    /// <summary>
    /// Füllt die Zellen eines Spiels mit KI-Fragen samt Bildern (M80): Spalte für Spalte entwerfen, Bilder dazu holen, und was
    /// dabei leer blieb, einmal nachfordern. <b>Gespeichert wird nichts</b> - das tut <c>Spielanlage</c>, wenn der Spielleiter es will.
    /// <para>
    /// Jede Zelle meldet ihren Stand selbst. Was fertig ist, bleibt auch nach Abbruch oder Fehler, und ein neuer Lauf füllt nur den Rest.
    /// </para>
    /// </summary>
    public sealed class KiSpielbau(
        Func<KiEntwurfAnfrage, CancellationToken, Task<KiEntwurfAntwort>> frageKi, Func<Exception, bool> istMeldung)
    {
        /// <summary>Nach so vielen Fehlschlägen hintereinander ist es kein Ausrutscher mehr.</summary>
        private const int MaxFehlerInFolge = 2;

        private const string NichtsGeliefert = "Die KI hat hierfür nichts Brauchbares geliefert.";

        private readonly Lock sperre = new();
        private readonly List<FragenAehnlichkeit.Kandidat> vergleich = [];
        private readonly Dictionary<string, List<string>> bekannt = new(StringComparer.CurrentCultureIgnoreCase);
        private readonly List<string> verworfen = [];
        private int fehlerInFolge;

        /// <summary>Wie viele Anfragen zugleich laufen dürfen. Claude Code auf dem PC arbeitet ohnehin eine nach der anderen ab.</summary>
        public int Gleichzeitig { get; init; } = 1;

        /// <summary>Woher die Bilder kommen; ohne bleibt es bei Text. Während eines Laufs nicht wechseln.</summary>
        public KiSpielbilder? Bilder { get; set; }

        /// <summary>Was die KI anmerkt, je Meldung ein Satz.</summary>
        public event Action<string>? Meldung;

        public int? VerbleibendHeute { get; private set; }

        /// <summary>Was es außerhalb dieses Spiels schon gibt: eine ähnliche Frage kommt nicht noch einmal.</summary>
        public void Kenne(Fragenbestand bestand)
        {
            vergleich.AddRange(bestand.Fragen.Select(Kandidat));

            var jeKategorie = bestand.Fragen.ToLookup(f => f.CategoryId, f => f.Designation);

            foreach (var (name, id) in SpielfeldFueller.NachName(bestand.Kategorien))
                bekannt[name] = [.. jeKategorie[id]];
        }

        /// <summary>Welche Fragen es zu einem Thema schon gibt, wenn seine Kategorie anders heißt.</summary>
        public void Kenne(string thema, IEnumerable<string> vorhanden) => bekannt[thema] = [.. vorhanden];

        /// <summary>Der Spielleiter will diese Frage nicht. Die Zelle ist wieder offen, und dieselbe kommt nicht noch einmal.</summary>
        public void Verwirf(KiSpielzelle zelle)
        {
            if (zelle.Frage != null)
                verworfen.Insert(0, Name(zelle));

            zelle.Leere();
        }

        /// <summary>Füllt die offenen und leeren unter <paramref name="ziele"/>.</summary>
        /// <param name="auftrag">Der Auftrag für das ganze Spiel.</param>
        /// <param name="alle">Alle Zellen - die KI erfährt, welche Fragen schon dastehen.</param>
        /// <param name="ziele">Welche davon gefüllt werden sollen.</param>
        /// <param name="ct">Bricht den Lauf ab.</param>
        /// <returns><c>null</c>, oder warum der Lauf vorzeitig endete.</returns>
        public async Task<string?> FuelleAsync(
            KiSpielauftrag auftrag, IReadOnlyCollection<KiSpielzelle> alle, IReadOnlyCollection<KiSpielzelle> ziele, CancellationToken ct)
        {
            fehlerInFolge = 0;

            try
            {
                // Beim zweiten Mal ohne Fragen, die ein Bild brauchen: an fehlenden Bildern scheitert der erste Durchgang am ehesten.
                await DurchgangAsync(new Lauf(auftrag, alle, Nachbesserung: false), ziele, ct);
                await DurchgangAsync(new Lauf(auftrag, alle, Nachbesserung: true), ziele, ct);
                return null;
            }
            catch (Exception e) when (istMeldung(e))
            {
                return e.Message;
            }
            finally
            {
                foreach (var zelle in ziele.Where(z => z.Stand == KiZellenstand.Entwirft))
                    zelle.Leere();
            }
        }

        private sealed record Lauf(KiSpielauftrag Auftrag, IReadOnlyCollection<KiSpielzelle> Alle, bool Nachbesserung);

        private async Task DurchgangAsync(Lauf lauf, IReadOnlyCollection<KiSpielzelle> ziele, CancellationToken ct)
        {
            var portionen = ziele.Where(z => z.Frage == null)
                .GroupBy(z => z.Plan.X).OrderBy(g => g.Key)
                .SelectMany(g => KiSpielplan.Portionen(g.OrderBy(z => z.Plan.Y).ToList()))
                .ToList();

            using var platz = new SemaphoreSlim(Math.Max(1, Gleichzeitig));
            using var ende = CancellationTokenSource.CreateLinkedTokenSource(ct);

            async Task Bearbeite(KiSpielzelle[] zellen)
            {
                try
                {
                    IReadOnlyList<KiSpielbilder.Auftrag> bildauftraege;
                    await platz.WaitAsync(ende.Token);

                    try
                    {
                        // Der frei gewordene Platz kann schneller sein als der Abbruch, der ihn frei machte.
                        ende.Token.ThrowIfCancellationRequested();
                        bildauftraege = await EntwirfAsync(lauf, zellen, ende.Token);
                    }
                    finally
                    {
                        platz.Release();
                    }

                    // Außerhalb des Platzes: während Bilder kommen, schreibt die KI schon an der nächsten Spalte.
                    if (Bilder != null && bildauftraege.Count > 0)
                        await Bilder.HoleAsync(bildauftraege, ende.Token);
                }
                catch
                {
                    await ende.CancelAsync();
                    throw;
                }
            }

            var laeufe = portionen.Select(Bearbeite).ToList();

            try
            {
                await Task.WhenAll(laeufe);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && laeufe.FirstOrDefault(l => l.IsFaulted) is { } ursache)
            {
                // Die übrigen brachen nur ab, weil einer scheiterte - der zählt.
                await ursache;
            }
        }

        /// <summary>Eine Anfrage an die KI. Liefert, wofür noch Bilder zu holen sind.</summary>
        private async Task<IReadOnlyList<KiSpielbilder.Auftrag>> EntwirfAsync(Lauf lauf, KiSpielzelle[] zellen, CancellationToken ct)
        {
            foreach (var zelle in zellen)
                zelle.Beginne();

            KiEntwurfAntwort antwort;

            try
            {
                var auftrag = Bilder is { Aus: false } ? lauf.Auftrag : lauf.Auftrag with { Bilder = false };
                var anfrage = KiSpielplan.HatTypen(auftrag)
                    ? KiSpielplan.Anfrage(auftrag, [.. zellen.Select(z => z.Plan)], Vorhanden(lauf.Alle, zellen[0].Plan), lauf.Nachbesserung)
                    : throw new KiFehler("Ohne Bildersuche gibt es keine Aufdeckfragen, und andere Fragetypen sind nicht angekreuzt.");

                antwort = await frageKi(anfrage, ct);
                fehlerInFolge = 0;
            }
            catch (Exception e) when (istMeldung(e))
            {
                foreach (var zelle in zellen)
                    zelle.Leere(e.Message);

                if (++fehlerInFolge >= MaxFehlerInFolge)
                    throw;

                return [];
            }

            VerbleibendHeute = antwort.VerbleibendHeute;

            foreach (var hinweis in antwort.Hinweise.Where(h => !string.IsNullOrWhiteSpace(h)))
                Meldung?.Invoke($"{zellen[0].Plan.Thema.Titel}: {hinweis}");

            return Verteile(lauf, zellen, antwort.Entwuerfe);
        }

        private List<KiSpielbilder.Auftrag> Verteile(Lauf lauf, KiSpielzelle[] zellen, IReadOnlyList<KiFrageEntwurf> entwuerfe)
        {
            var auftraege = new List<KiSpielbilder.Auftrag>();
            var paare = KiSpielplan.Ordne([.. zellen.Select(z => z.Plan)], entwuerfe).ToDictionary(p => p.Zelle, p => p.Entwurf);

            foreach (var zelle in zellen)
            {
                if (!paare.TryGetValue(zelle.Plan, out var entwurf))
                {
                    zelle.Leere(NichtsGeliefert);
                    continue;
                }

                if (!lauf.Auftrag.Typen.Contains(entwurf.Typ))
                {
                    zelle.Leere($"Die KI hat einen abgewählten Fragetyp genommen ({QuestionTypeProfiles.For(entwurf.Typ).DisplayName}).");
                    continue;
                }

                var ergebnis = KiEntwurfUebersetzer.Baue(entwurf, Guid.Empty, _ => null, DateTime.Today);

                if (ergebnis.Frage is not { } frage)
                {
                    zelle.Leere(ergebnis.Hinweise.LastOrDefault() ?? NichtsGeliefert);
                    continue;
                }

                if (Gleiche(frage) is { } gleiche)
                {
                    zelle.Leere($"„{frage.Designation}“ weggelassen, die Frage ähnelt „{gleiche}“.");
                    continue;
                }

                // Nachgefordert wird ohne Bildfragen; nennt die KI trotzdem ein Bild, ist es Beiwerk.
                var bildNoetig = entwurf.Typ == QuestionType.Reveal || !lauf.Nachbesserung && KiSpielbilder.FragtNachBild(entwurf);

                if (Bilder is { Aus: false } && ergebnis.Bildplaetze.Count > 0)
                {
                    zelle.Entworfen(frage, entwurf, suchtBilder: true);
                    auftraege.Add(new KiSpielbilder.Auftrag(zelle, ergebnis.Bildplaetze, bildNoetig));
                }
                else if (bildNoetig)
                {
                    zelle.Leere(KiSpielbilder.OhneBild);
                }
                else
                {
                    KiSpielbilder.RaeumeLeereSchritte(frage);
                    zelle.Entworfen(frage, entwurf, suchtBilder: false);
                }
            }

            return auftraege;
        }

        /// <summary>Die Bezeichnung einer ähnlichen Frage; ohne merkt sich der Bau die neue.</summary>
        private string? Gleiche(QuestionBase frage)
        {
            lock (sperre)
            {
                if (FragenAehnlichkeit.Finde(frage.QuestionText, vergleich, Guid.Empty, 1) is [var (gleiche, _), ..])
                    return gleiche.Bezeichnung;

                vergleich.Add(Kandidat(frage));
                return null;
            }
        }

        private static FragenAehnlichkeit.Kandidat Kandidat(QuestionBase frage) => new(frage.Id, frage.QuestionText, frage.Designation);

        /// <summary>Was schon da ist oder nicht gefallen hat, die eigene Spalte zuerst - in die Anfrage passt nur ein Teil.</summary>
        private IEnumerable<string> Vorhanden(IReadOnlyCollection<KiSpielzelle> alle, KiZellenplan plan)
        {
            var belegt = alle.Where(z => z.Frage != null).ToLookup(z => z.Plan.X == plan.X, Name);

            return [.. belegt[true], .. verworfen, .. belegt[false], .. bekannt.GetValueOrDefault(plan.Thema.Titel) ?? []];
        }

        /// <summary>Samt Antwort: an ihr erkennt die KI die Wiederholung.</summary>
        private static string Name(KiSpielzelle zelle)
            => string.IsNullOrWhiteSpace(zelle.Entwurf!.Aufloesung) ? zelle.Frage!.Designation : $"{zelle.Frage!.Designation} ({zelle.Entwurf.Aufloesung})";
    }
}
