using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using static Quizzer.Logic.Demo.DemoDataSeeder;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Trägt in ein vorhandenes Demospiel nach, was seit seiner Ausgabe dazukam (M69). Schon gespielte Zellen und alles, was
    /// jemand am Spiel geändert hat, bleiben unberührt.
    /// </summary>
    internal static class Demospielerweiterung
    {
        /// <summary>Der Kopf der Spalten für neue Fragen zu einem Thema, dessen Spalte voll ist.</summary>
        internal const string NeuSpalte = "Neu dabei";

        /// <param name="spielId">Das Demospiel; es enthält mindestens eine Frage der Vorlage.</param>
        /// <param name="vorlage">Der Inhalt dieser Programmfassung.</param>
        /// <param name="stand">Die auf diesem Rechner gemerkte Ausgabe; die Fragen im Spiel können schon weiter sein.</param>
        /// <returns>Wie viele Fragen, Personen und Teams dazukamen.</returns>
        internal static async Task<int> ErweitereAsync(Guid spielId, Demovorlage vorlage, int stand)
        {
            using var fragen = new QuestionBasesController();
            using var spiele = new GamesController(fragen);

            var spiel = (await spiele.GetAsync(spielId))!;
            var ids = vorlage.Baue(Guid.Empty).SelectMany(s => s.Zellen)
                .ToDictionary(z => DemoFragenId.Fuer(spielId, z.Frage.Designation), z => z.Seit);
            var gesucht = ids.Keys.ToList();
            var vorhanden = await fragen.EntitySet.Where(q => gesucht.Contains(q.Id))
                .Select(q => new { q.Id, q.CategoryId }).ToListAsync();

            var geliefert = Math.Max(stand, vorhanden.Max(q => ids[q.Id]));
            var neue = vorlage.Baue(vorhanden[0].CategoryId)
                .SelectMany(s => s.Zellen.Where(z => z.Seit > geliefert).Select(z => (s.Thema, Zelle: z)))
                .ToList();

            var personen = await DemoMannschaft.ErgaenzeAsync(spiel, vorlage, geliefert);

            if (neue.Count > 0)
                await SetzeEinAsync(fragen, spiel, neue);

            return neue.Count + personen;
        }

        /// <summary>Fragen, neue Spalten und Zellen in einem Speichervorgang.</summary>
        private static async Task SetzeEinAsync(QuestionBasesController fragen, Game spiel, List<(string Thema, AbendZelle Zelle)> neue)
        {
            using var spiele = new GamesController(fragen);
            using var koepfe = new HeadersController(fragen);
            using var zellen = new GameGridCoordinatesController(fragen);

            var themenVorher = Themen(spiel).ToHashSet();
            var breite = spiel.Width;

            foreach (var (thema, inhalt) in neue)
            {
                inhalt.Frage.Id = DemoFragenId.Fuer(spiel.Id, inhalt.Frage.Designation);
                inhalt.Frage.OwnerPlayerId = spiel.ModeratorPlayerId;
                await fragen.SaveWithStepsAsync(inhalt.Frage);

                // Ein ganz neues Thema bekommt seine eigene Spalte, sonst geht es in eine freie Zelle des Themas.
                var ausweich = themenVorher.Contains(thema) ? NeuSpalte : thema;
                var platz = FreieZelle(spiel, thema) ?? FreieZelle(spiel, ausweich) ?? NeueSpalte(spiel, ausweich);

                platz.Game = spiel;
                platz.QuestionBase = inhalt.Frage;
                platz.QuestionBaseId = inhalt.Frage.Id;
                platz.SpecialRule = inhalt.Regel;
                platz.SpecialRuleAnnounced = inhalt.Angekuendigt;
                platz.SpecialRuleVariant = inhalt.Spielweise;
                platz.CalculateAndSetCurrentPoints();
            }

            if (spiel.Width > breite)
                await spiele.UpdateAsync(spiel);

            foreach (var kopf in spiel.Headers.Where(h => h.HeaderType == HeaderType.Column && h.Index > breite))
                await koepfe.InsertAsync(kopf);

            var gesetzt = neue.Select(n => n.Zelle.Frage.Id).ToHashSet();

            foreach (var zelle in spiel.GameGridCoordinates)
            {
                if (zelle.X >= breite)
                    await zellen.InsertAsync(zelle);
                else if (zelle.QuestionBaseId is { } id && gesetzt.Contains(id))
                    await zellen.UpdateAsync(zelle);
            }

            await fragen.SaveChangesAsync();
        }

        private static IEnumerable<string> Themen(Game spiel)
            => spiel.Headers.Where(h => h.HeaderType == HeaderType.Column && h.Index <= spiel.Width).Select(h => h.Designation);

        private static GameGridCoordinate? FreieZelle(Game spiel, string thema)
        {
            var spalten = spiel.Headers.Where(h => h.HeaderType == HeaderType.Column && h.Designation == thema).Select(h => h.Index - 1).ToHashSet();

            return spiel.GameGridCoordinates
                .Where(z => spalten.Contains(z.X) && z.X < spiel.Width && z.Y < spiel.Height && z.QuestionBaseId == null && !z.IsDone)
                .OrderBy(z => z.X).ThenBy(z => z.Y)
                .FirstOrDefault();
        }

        /// <summary>Hängt rechts eine leere Spalte an und liefert ihre oberste Zelle.</summary>
        private static GameGridCoordinate NeueSpalte(Game spiel, string thema)
        {
            var x = spiel.Width++;

            spiel.Headers.Add(Kopf(spiel.Id, HeaderType.Column, x, thema));

            var zellen = Enumerable.Range(0, spiel.Height).Select(y => AbendRasterzelle(spiel, x, y, null)).ToList();

            return zellen[0];
        }
    }
}
