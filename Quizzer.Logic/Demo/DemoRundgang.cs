using Quizzer.DataModels.Models.Base;
using static Quizzer.Logic.Demo.DemoDataSeeder;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Der Rundgang (M63, <c>demo-alles</c>): ein einziges Spiel, in dem jeder Fragetyp, jede Minispiel-Art und jede Sonderregel
    /// außerhalb des Teamspiels vorkommt, dazu je eine Frage mit Bild, Ton und Video. Was Teams braucht, steht im Teamabend.
    /// Inhalt: <see cref="DemoRundgangInhalt"/>.
    /// </summary>
    public static class DemoRundgang
    {
        /// <summary>Wie das Spiel heißt - mit laufender Nummer dahinter.</summary>
        public const string Name = "Alles einmal";

        /// <param name="Spiel">Das angelegte Spiel samt Zellen.</param>
        /// <param name="Fragen">Anzahl neuer Fragen.</param>
        public sealed record Ergebnis(Game Spiel, int Fragen);

        /// <summary>
        /// Legt den Rundgang an; jeder Lauf ein weiteres, durchnummeriertes Spiel samt eigener Fragen. Bewusst ohne Joker: die
        /// Joker-Runde ginge sonst vor jeder gewöhnlichen Frage auf.
        /// </summary>
        /// <param name="leiterId">Wer leitet und die Fragen besitzt; ohne Angabe der Demo-Moderator.</param>
        /// <returns><c>null</c>, wenn sich die Medien nicht in den Ressourcenordner schreiben lassen - dann entsteht nichts.</returns>
        public static async Task<Ergebnis?> CreateAsync(Guid? leiterId = null)
        {
            if (!DemoBilder.SchreibeAlle())
                return null;

            var kategorie = await AbendKategorieAsync(Name);
            var spieler = await DemoSpielerAsync(leiterId);
            var spalten = DemoRundgangInhalt.Baue(kategorie.Id).ToList();
            var zellen = spalten.SelectMany(s => s.Zellen).ToList();

            foreach (var zelle in zellen)
            {
                zelle.Frage.OwnerPlayerId = spieler[^1].Id;
                await SaveQuestionAsync(zelle.Frage);
            }

            return new Ergebnis(await AbendSpielAsync(Name, spalten, spieler), zellen.Count);
        }
    }
}
