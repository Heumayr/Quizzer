namespace Quizzer.DataModels.Questions.Minispiele
{
    /// <summary>Wie weit ein Spieler bei der Farbfolge ist (M53).</summary>
    /// <param name="Laenge">Die laengste richtig nachgetippte Folge; 0, solange keine gelang.</param>
    /// <param name="Fertig">Ein Fehler (oder die laengste Folge ueberhaupt) beendet das Spiel fuer ihn.</param>
    public sealed record FarbfolgeStand(int Laenge, bool Fertig);

    /// <summary>Was die Farbfolge ergeben hat.</summary>
    /// <param name="Staende">Je Spieler mit mindestens einer Abgabe sein Stand.</param>
    /// <param name="Gewinner">Die laengste Folge; leer, wenn keinem eine gelang.</param>
    /// <param name="Vorschlaege">Die Punkte der Gewinner mit Grund (E1).</param>
    public sealed record FarbfolgeErgebnis(
        IReadOnlyDictionary<Guid, FarbfolgeStand> Staende, IReadOnlySet<Guid> Gewinner,
        IReadOnlyDictionary<Guid, Punktevorschlag> Vorschlaege);

    /// <summary>
    /// Die Farbfolge (M53): alle bekommen dieselbe Folge, jeder in seinem Tempo. Nach jeder richtig nachgetippten kommt eine Farbe
    /// dazu, der erste Fehler beendet das Spiel fuer diesen Spieler. Die laengste Folge gewinnt die Feldpunkte, bei Gleichstand alle.
    /// </summary>
    public static class FarbfolgeEvaluator
    {
        /// <summary>So viele Farben - jede am Telefon mit eigenem Zeichen, nie nur Farbe.</summary>
        public const int Farben = 4;

        /// <summary>Mit so vielen Farben faengt es an - eine und zwei merkt sich jeder.</summary>
        public const int StartLaenge = 3;

        /// <summary>Laenger wird die Folge nicht; wer sie schafft, ist fertig.</summary>
        public const int MaxLaenge = 25;

        /// <summary>So lange steht jede Farbe da; der Index ist <c>MinigameQuestion.Variant</c>.</summary>
        public static int SchrittMs(int spielweise) => spielweise == 1 ? 350 : 650;

        public static FarbfolgeErgebnis Werte(
            IReadOnlyDictionary<Guid, FarbfolgeStand> staende, int feldpunkte, Kontostaende konten)
        {
            ArgumentNullException.ThrowIfNull(konten);

            var gewinner = Gewinner(staende);
            var vorschlaege = new Dictionary<Guid, Punktevorschlag>();

            foreach (var id in gewinner)
            {
                var punkte = konten.Kappe(id, feldpunkte);

                if (punkte != 0)
                    vorschlaege[id] = new(punkte, $"Farbfolge: {Describe(staende[id])} – die längste {Punkteanteil.Text(punkte)}");
            }

            return new(staende, gewinner, vorschlaege);
        }

        /// <summary>Die laengste Folge gewinnt; keine geschafft gewinnt nie.</summary>
        public static IReadOnlySet<Guid> Gewinner(IReadOnlyDictionary<Guid, FarbfolgeStand> staende)
        {
            ArgumentNullException.ThrowIfNull(staende);

            var beste = staende.Values.Select(s => s.Laenge).DefaultIfEmpty(0).Max();
            return beste > 0 ? staende.Where(s => s.Value.Laenge == beste).Select(s => s.Key).ToHashSet() : new HashSet<Guid>();
        }

        /// <summary>„7 Farben“ - fuer Beamer, Karte und Buzzer-Fenster dieselben Worte.</summary>
        public static string Describe(FarbfolgeStand? stand) => stand is { Laenge: > 0 } s ? $"{s.Laenge} Farben" : "keine Folge";

        /// <summary>Der Satz auf der Spielerkarte.</summary>
        public static string Describe(FarbfolgeErgebnis ergebnis, Guid spieler)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);

            return ergebnis.Staende.GetValueOrDefault(spieler) is not { } stand ? "Keine Abgabe – von Hand werten"
                : Describe(stand) + (ergebnis.Gewinner.Contains(spieler) ? " – die längste" : " – nicht die längste");
        }
    }

    /// <summary>Die Farbfolge am Beamer (M53): nur, wie weit jeder ist - die Folge selbst sieht hier niemand.</summary>
    public static class FarbfolgeTafel
    {
        public static IReadOnlyList<ReaktionTafelZeile> Rennen(
            IReadOnlyDictionary<Guid, FarbfolgeStand> staende, IEnumerable<(Guid Id, string Name)> spieler)
            => Zeilen(staende, spieler, new HashSet<Guid>(), laeuft: true);

        public static IReadOnlyList<ReaktionTafelZeile> Ende(FarbfolgeErgebnis ergebnis, IEnumerable<(Guid Id, string Name)> spieler)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);
            return Zeilen(ergebnis.Staende, spieler, ergebnis.Gewinner, laeuft: false);
        }

        private static List<ReaktionTafelZeile> Zeilen(
            IReadOnlyDictionary<Guid, FarbfolgeStand> staende, IEnumerable<(Guid Id, string Name)> spieler,
            IReadOnlySet<Guid> gewinner, bool laeuft)
        {
            ArgumentNullException.ThrowIfNull(staende);
            ArgumentNullException.ThrowIfNull(spieler);

            var vorn = Math.Max(1, staende.Values.Select(s => s.Laenge).DefaultIfEmpty(0).Max());

            return spieler
                .Select(s => (s.Id, s.Name, Stand: staende.GetValueOrDefault(s.Id)))
                .OrderByDescending(z => z.Stand?.Laenge ?? 0)
                .ThenBy(z => z.Name, StringComparer.CurrentCulture)
                .Select(z => new ReaktionTafelZeile(z.Name,
                    FarbfolgeEvaluator.Describe(z.Stand) + (laeuft && z.Stand?.Fertig == true ? " – fertig" : string.Empty),
                    gewinner.Contains(z.Id), (double)(z.Stand?.Laenge ?? 0) / vorn))
                .ToList();
        }
    }
}
