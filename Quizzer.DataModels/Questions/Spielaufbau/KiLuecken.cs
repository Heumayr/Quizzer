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
    /// Leere Zellen mit KI-Entwürfen füllen: welche Spalten in Frage kommen, was die KI gefragt wird und welcher Entwurf
    /// auf welche Zelle kommt. Ohne Netz und ohne Datenbank.
    /// </summary>
    public static class KiLuecken
    {
        /// <summary>So lang dürfen die Wünsche einer Anfrage sein - der Server weist mehr ab.</summary>
        public const int MaxWuenscheZeichen = 1000;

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

        /// <summary>Wie viele Aufrufe der KI die Spalte braucht - jeder zählt aufs Tageslimit.</summary>
        public static int Aufrufe(Lueckenspalte spalte)
            => (spalte.Zellen.Count + KiEntwurfAnfrage.MaxAnzahl - 1) / KiEntwurfAnfrage.MaxAnzahl;

        /// <summary>Die Zellen der Spalte in Portionen, wie sie ein Aufruf schafft.</summary>
        public static IEnumerable<GameGridCoordinate[]> Portionen(Lueckenspalte spalte) => spalte.Zellen.Chunk(KiEntwurfAnfrage.MaxAnzahl);

        /// <summary>Die Anfrage für eine Portion: je Zelle ein Entwurf, leicht oben, schwer unten.</summary>
        /// <param name="spiel">Das Spiel - seine Höhe sagt, wie schwer eine Zeile ist.</param>
        /// <param name="thema">Worum es in der Spalte geht.</param>
        /// <param name="zellen">Die Zellen dieser Portion.</param>
        /// <param name="vorhanden">Bezeichnungen schon vorhandener Fragen, die nicht noch einmal kommen sollen.</param>
        public static KiEntwurfAnfrage Anfrage(
            Game spiel, string thema, IReadOnlyCollection<GameGridCoordinate> zellen, IEnumerable<string> vorhanden)
        {
            var punkte = string.Join(", ", zellen.Select(z => Zielpunkte(spiel, z)));
            var wuensche = $"Die Entwürfe füllen eine Spalte im Spielfeld, von leicht nach schwer. Punkte der Reihe nach: {punkte}. "
                + "Keine Aufdeckfrage, es gibt kein Bild.";

            const string einleitung = " Diese Fragen gibt es schon, bitte andere: ";
            var genannt = new List<string>();
            var platz = MaxWuenscheZeichen - wuensche.Length - einleitung.Length - 1;

            foreach (var name in vorhanden.Select(n => n.Trim()).Where(n => n.Length > 0).Distinct())
            {
                if (name.Length + 2 > platz)
                    break;

                genannt.Add(name);
                platz -= name.Length + 2;
            }

            return new KiEntwurfAnfrage
            {
                Thema = thema.Length > 200 ? thema[..200] : thema,
                Anzahl = zellen.Count,
                Wuensche = genannt.Count == 0 ? wuensche : wuensche + einleitung + string.Join("; ", genannt) + ".",
            };
        }

        /// <summary>Was eine Frage in dieser Zeile ungefähr wert sein soll, in Hunderterschritten.</summary>
        public static int Zielpunkte(Game spiel, GameGridCoordinate zelle)
        {
            var anteil = spiel.Height > 1 ? (double)zelle.Y / (spiel.Height - 1) : 0;
            var roh = LeichtestePunkte + anteil * (SchwerstePunkte - LeichtestePunkte);
            return (int)Math.Round(roh / 100, MidpointRounding.AwayFromZero) * 100;
        }

        /// <summary>Verteilt die Fragen auf die Zellen, leicht oben. Überzählige bleiben übrig, fehlende lassen unten Zellen leer.</summary>
        public static IReadOnlyList<SpielfeldFueller.Belegung> Ordne(IEnumerable<GameGridCoordinate> zellen, IEnumerable<QuestionBase> fragen)
            => zellen.OrderBy(z => z.Y)
                .Zip(fragen.OrderBy(q => q.Points).ThenBy(q => q.Difficulty), (z, q) => new SpielfeldFueller.Belegung(z, q))
                .ToList();
    }
}
