using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>Eine Spalte mit leeren Zellen, für die sich Fragen entwerfen lassen.</summary>
    /// <param name="X">Die Spalte, ab 0.</param>
    /// <param name="Thema">Die Überschrift - oder der Name der Kategorie, die in der Spalte schon liegt.</param>
    /// <param name="KategorieId">Ihre Kategorie; <c>null</c>: es gibt noch keine dieses Namens, sie entsteht beim Übernehmen.</param>
    /// <param name="Zellen">Die leeren Zellen von oben nach unten.</param>
    public sealed record Lueckenspalte(int X, string Thema, Guid? KategorieId, IReadOnlyList<GameGridCoordinate> Zellen);

    /// <summary>
    /// Leere Zellen mit KI-Entwürfen füllen: welche Spalten in Frage kommen und was an welche Stelle gehört. Den Rest teilt es sich
    /// mit dem ganzen Spiel (<see cref="KiSpielplan"/>). Ohne Netz und ohne Datenbank.
    /// </summary>
    public static class KiLuecken
    {
        private const int LeichtestePunkte = 100;
        private const int SchwerstePunkte = 500;

        public sealed record Plan(IReadOnlyList<Lueckenspalte> Spalten, IReadOnlyList<string> Hinweise);

        /// <summary>Die Spalten mit Lücken. Ohne Überschrift und ohne Frage in der Spalte weiß niemand, worum es gehen soll.</summary>
        public static Plan Plane(Game spiel, IReadOnlyCollection<Category> kategorien)
        {
            ArgumentNullException.ThrowIfNull(spiel);

            var nachName = SpielfeldFueller.NachName(kategorien);
            var spalten = new List<Lueckenspalte>();
            var hinweise = new List<string>();

            foreach (var spalte in spiel.GameGridCoordinates.GroupBy(c => c.X).OrderBy(g => g.Key))
            {
                var leer = spalte.Where(c => !c.HatFrage && !Zellentausch.IsLocked(c)).OrderBy(c => c.Y).ToList();

                if (leer.Count == 0)
                    continue;

                var kopf = SpielfeldFueller.Ueberschrift(spiel, spalte.Key);
                var kategorie = SpielfeldFueller.KategorieDerSpalte(kopf, spalte, nachName);
                var thema = kopf ?? kategorien.FirstOrDefault(k => k.Id == kategorie)?.Designation.Trim();

                if (string.IsNullOrWhiteSpace(thema))
                    hinweise.Add($"Spalte {spalte.Key + 1}: ohne Überschrift bleibt sie leer – erst eintragen, worum es geht.");
                else
                    spalten.Add(new Lueckenspalte(spalte.Key, thema, kategorie, leer));
            }

            return new Plan(spalten, hinweise);
        }

        /// <summary>Der Auftrag zu diesem Spiel: alle seine Spalten, denn die KI soll die anderen Themen nicht vorwegnehmen.</summary>
        public static KiSpielauftrag Auftrag(Game spiel, IEnumerable<Lueckenspalte> luecken, bool bilder, string wuensche)
        {
            var koepfe = Enumerable.Range(0, spiel.Width).Select(x => SpielfeldFueller.Ueberschrift(spiel, x)).OfType<string>();

            return new KiSpielauftrag(
                spiel.Designation,
                [.. koepfe.Concat(luecken.Select(l => l.Thema)).Distinct(StringComparer.CurrentCultureIgnoreCase).Select(t => new KiSpielthema(t))],
                spiel.Height)
            {
                Bilder = bilder,
                Wuensche = wuensche.Trim(),
            };
        }

        /// <summary>Was an diese Stelle gehört: so viel wert und so schwer wie die Nachbarn in der Zeile, sonst nach ihrer Höhe.</summary>
        public static KiZellenplan Zellenplan(Game spiel, KiSpielauftrag auftrag, string thema, GameGridCoordinate zelle)
        {
            var nachbar = spiel.GameGridCoordinates
                .Where(c => c.Y == zelle.Y && c.QuestionBase is { Points: > 0 })
                .GroupBy(c => (c.QuestionBase!.Points, Stufe: (int)c.QuestionBase.Difficulty))
                .OrderByDescending(g => g.Count())
                .FirstOrDefault()?.Key;

            return new KiZellenplan(zelle.X, zelle.Y, new KiSpielthema(thema), new KiReihe
            {
                Nummer = zelle.Y + 1,
                Punkte = nachbar?.Points ?? Zielpunkte(spiel, zelle),
                Schwierigkeit = nachbar?.Stufe ?? KiSpielplan.Schwierigkeit(KiNiveau.Gemischt, zelle.Y, spiel.Height),
                Typ = KiSpielplan.Typ(auftrag, zelle.X, zelle.Y),
            });
        }

        /// <summary>Was eine Frage in dieser Zeile ungefähr wert sein soll, in Hunderterschritten.</summary>
        public static int Zielpunkte(Game spiel, GameGridCoordinate zelle)
        {
            var anteil = spiel.Height > 1 ? (double)zelle.Y / (spiel.Height - 1) : 0;
            var roh = LeichtestePunkte + anteil * (SchwerstePunkte - LeichtestePunkte);
            return (int)Math.Round(roh / 100, MidpointRounding.AwayFromZero) * 100;
        }
    }
}
