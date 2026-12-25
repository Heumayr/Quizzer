using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using static Quizzer.Logic.Demo.DemoDataSeeder;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Hält die Demospiele beim Programmstart aktuell (M66): beim ersten Lauf entstehen sie samt Mitspielern und Teams, später
    /// kommt in die vorhandenen, was eine neue Programmfassung mitbringt. Was jemand gelöscht hat, kommt nicht zurück.
    /// Ob angelegt werden darf - nicht nach dem Zurücksetzen der Datenbank -, entscheidet der Aufrufer.
    /// </summary>
    public static class Demospielpflege
    {
        /// <param name="LeiterId">Wer neue Demospiele leitet.</param>
        /// <param name="DarfAnlegen">Ob fehlende Demospiele entstehen dürfen.</param>
        /// <param name="NurGeleitetVon">Nur die Spiele dieser Person erweitern; ohne Angabe alle.</param>
        /// <param name="Stand">Die Ausgabe, die auf diesem Rechner zuletzt ausgeliefert wurde; 0 beim ersten Lauf.</param>
        public sealed record Auftrag(Guid? LeiterId, bool DarfAnlegen, Guid? NurGeleitetVon = null, int Stand = 0);

        /// <param name="Neu">Die Namen der angelegten Spiele.</param>
        /// <param name="Erweitert">Die Bezeichnungen der Spiele, in die etwas dazukam.</param>
        /// <param name="Stand">Die nun ausgelieferte Ausgabe - der Aufrufer merkt sie sich.</param>
        public sealed record Ergebnis(IReadOnlyList<string> Neu, IReadOnlyList<string> Erweitert, int Stand);

        /// <summary>
        /// Legt an und erweitert. Lassen sich die Medien nicht schreiben, geschieht nichts, und der Stand bleibt: der nächste
        /// Start versucht es wieder.
        /// </summary>
        public static Task<Ergebnis> PflegeAsync(Auftrag auftrag) => PflegeAsync(auftrag, Demovorlage.Alle);

        internal static async Task<Ergebnis> PflegeAsync(Auftrag auftrag, IReadOnlyList<Demovorlage> vorlagen)
        {
            var ausgabe = vorlagen.Max(v => v.Ausgabe);

            if (auftrag.Stand >= ausgabe || !DemoBilder.SchreibeAlle())
                return new([], [], auftrag.Stand);

            var neu = new List<string>();
            var erweitert = new List<string>();
            var gefunden = false;

            foreach (var vorlage in vorlagen)
            {
                var spiele = await FindeAsync(vorlage);
                gefunden |= spiele.Count > 0;

                foreach (var spiel in spiele.Where(s => auftrag.NurGeleitetVon == null || s.ModeratorPlayerId == auftrag.NurGeleitetVon))
                {
                    if (await Demospielerweiterung.ErweitereAsync(spiel.Id, vorlage, auftrag.Stand) > 0)
                        erweitert.Add(spiel.Designation);
                }

                if (spiele.Count == 0 && auftrag.DarfAnlegen && vorlage.Seit > auftrag.Stand && !await GabEsSchonAsync(vorlage))
                {
                    await vorlage.LegeAnAsync(auftrag.LeiterId);
                    neu.Add(vorlage.Name);
                }
            }

            // Wer nichts hat und nichts anlegen darf, bekommt keinen Stand: er könnte es später dürfen.
            return new(neu, erweitert, gefunden || auftrag.DarfAnlegen ? ausgabe : auftrag.Stand);
        }

        /// <summary>Die Spiele dieser Vorlage, erkannt an den abgeleiteten Ids ihrer Fragen.</summary>
        private static async Task<List<Game>> FindeAsync(Demovorlage vorlage)
        {
            using var fragen = new QuestionBasesController();
            using var spiele = new GamesController(fragen);

            var ids = (await fragen.EntitySet.Select(q => q.Id).ToListAsync()).ToHashSet();
            var bezeichnungen = vorlage.Baue(Guid.Empty).SelectMany(s => s.Zellen).Select(z => z.Frage.Designation).ToList();

            return (await spiele.GetAllAsync()).Where(s => bezeichnungen.Any(b => ids.Contains(DemoFragenId.Fuer(s.Id, b)))).ToList();
        }

        /// <summary>
        /// Beim Löschen eines Spiels bleibt seine Kategorie stehen. Steht sie da ohne Spiel, hat es jemand gelöscht - vielleicht
        /// auf einem anderen Rechner, dann weiß es der gemerkte Stand hier nicht.
        /// </summary>
        private static async Task<bool> GabEsSchonAsync(Demovorlage vorlage)
        {
            using var kategorien = new CategoriesController();
            return await kategorien.EntitySet.AnyAsync(k => k.Designation == $"{Marke} {vorlage.Name}");
        }
    }
}
