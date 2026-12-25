namespace Quizzer.DataModels.Questions.Minispiele
{
    /// <summary>Eine angenommene Wahl, gemeldet an den Spielleiter - was gewaehlt wurde, erfaehrt er erst mit dem Ende der Runde.</summary>
    public sealed record HoeherTieferAbgabe;

    /// <summary>Was „Höher oder tiefer“ ergeben hat (M53).</summary>
    /// <param name="Geschafft">Je Mitspieler, so viele Runden er ohne Fehler ueberstanden hat.</param>
    /// <param name="Gespielt">So viele Runden sind gespielt.</param>
    /// <param name="Gewinner">Wer am weitesten kam; leer, wenn schon die erste Runde alle erwischt hat.</param>
    /// <param name="Vorschlaege">Die Punkte der Gewinner mit Grund (E1).</param>
    public sealed record HoeherTieferErgebnis(
        IReadOnlyDictionary<Guid, int> Geschafft, int Gespielt, IReadOnlySet<Guid> Gewinner,
        IReadOnlyDictionary<Guid, Punktevorschlag> Vorschlaege)
    {
        public bool IstDabei(Guid spieler) => Geschafft.GetValueOrDefault(spieler) >= Gespielt;
    }

    /// <summary>
    /// „Höher oder tiefer“ (M53): wer falsch liegt oder nichts waehlt, ist raus. Wer am weitesten kommt, bekommt die Feldpunkte -
    /// fliegen die letzten gemeinsam, teilen sie den Sieg und bekommen sie jeder ganz.
    /// </summary>
    public static class HoeherTieferEvaluator
    {
        /// <summary>Ob die Wahl stimmt; bei zwei gleichen Werten stimmt jede.</summary>
        public static bool Richtig(VergleichsWert bisher, VergleichsWert naechster, bool hoeher)
        {
            ArgumentNullException.ThrowIfNull(bisher);
            ArgumentNullException.ThrowIfNull(naechster);

            return naechster.Zahl == bisher.Zahl || naechster.Zahl > bisher.Zahl == hoeher;
        }

        /// <summary>So viele Runden vom Anfang an hat dieser Spieler ohne Fehler ueberstanden.</summary>
        /// <param name="runden">Je Runde, wer gewaehlt hat und ob es stimmte; wer fehlt, hat nichts gewaehlt.</param>
        public static int Geschafft(IReadOnlyList<IReadOnlyDictionary<Guid, bool>> runden, Guid spieler)
        {
            ArgumentNullException.ThrowIfNull(runden);

            return runden.TakeWhile(r => r.GetValueOrDefault(spieler)).Count();
        }

        public static HoeherTieferErgebnis Werte(
            IReadOnlyList<IReadOnlyDictionary<Guid, bool>> runden, IEnumerable<Guid> spieler, int feldpunkte, Kontostaende konten)
        {
            ArgumentNullException.ThrowIfNull(runden);
            ArgumentNullException.ThrowIfNull(spieler);
            ArgumentNullException.ThrowIfNull(konten);

            var geschafft = spieler.Distinct().ToDictionary(id => id, id => Geschafft(runden, id));
            var beste = geschafft.Values.DefaultIfEmpty(0).Max();
            var gewinner = Gewinner(geschafft);
            var vorschlaege = new Dictionary<Guid, Punktevorschlag>();

            foreach (var id in gewinner)
            {
                var punkte = konten.Kappe(id, feldpunkte);

                if (punkte != 0)
                    vorschlaege[id] = new(punkte, $"Höher oder tiefer: {Runden(beste)} geschafft – am weitesten {Punkteanteil.Text(punkte)}");
            }

            return new(geschafft, runden.Count, gewinner, vorschlaege);
        }

        /// <summary>Wer am weitesten kam; wer keine Runde schaffte, gewinnt nie.</summary>
        public static IReadOnlySet<Guid> Gewinner(IReadOnlyDictionary<Guid, int> geschafft)
        {
            ArgumentNullException.ThrowIfNull(geschafft);

            var beste = geschafft.Values.DefaultIfEmpty(0).Max();
            return beste > 0 ? geschafft.Where(g => g.Value == beste).Select(g => g.Key).ToHashSet() : new HashSet<Guid>();
        }

        /// <summary>Der Satz auf Spielerkarte und Tafel.</summary>
        public static string Describe(HoeherTieferErgebnis ergebnis, Guid spieler)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);

            var geschafft = ergebnis.Geschafft.GetValueOrDefault(spieler);
            return ergebnis.IstDabei(spieler) ? $"dabei – {Runden(geschafft)} geschafft" : $"raus in Runde {geschafft + 1}";
        }

        /// <summary>„Big Ben: 96 m – tiefer“ - nach der Runde am Beamer.</summary>
        public static string Aufloesung(VergleichsWert bisher, VergleichsWert naechster)
        {
            ArgumentNullException.ThrowIfNull(bisher);
            ArgumentNullException.ThrowIfNull(naechster);

            var lage = naechster.Zahl == bisher.Zahl ? "gleich – beides zählt" : naechster.Zahl > bisher.Zahl ? "höher" : "tiefer";
            return $"{naechster.Name}: {naechster.Anzeige} – {lage}";
        }

        private static string Runden(int n) => n == 1 ? "1 Runde" : $"{n} Runden";
    }

    /// <summary>„Höher oder tiefer“ am Beamer (M53).</summary>
    public static class HoeherTieferTafel
    {
        /// <summary>Waehrend der Runde: wer gewaehlt hat (nicht was) und wer schon raus ist.</summary>
        public static IReadOnlyList<ReaktionTafelZeile> Laeuft(
            IReadOnlyList<IReadOnlyDictionary<Guid, bool>> runden, IReadOnlySet<Guid> gewaehlt, IEnumerable<(Guid Id, string Name)> spieler)
        {
            ArgumentNullException.ThrowIfNull(runden);
            ArgumentNullException.ThrowIfNull(gewaehlt);
            ArgumentNullException.ThrowIfNull(spieler);

            return spieler
                .Select(s => (s.Id, s.Name, Geschafft: HoeherTieferEvaluator.Geschafft(runden, s.Id)))
                .OrderByDescending(z => z.Geschafft)
                .ThenBy(z => z.Name, StringComparer.CurrentCulture)
                .Select(z => new ReaktionTafelZeile(z.Name,
                    z.Geschafft < runden.Count ? $"raus in Runde {z.Geschafft + 1}" : gewaehlt.Contains(z.Id) ? "✓ gewählt" : "…", false))
                .ToList();
        }

        /// <param name="ende">Erst am Ende markiert die Tafel den Sieger.</param>
        public static IReadOnlyList<ReaktionTafelZeile> Stand(
            HoeherTieferErgebnis ergebnis, IEnumerable<(Guid Id, string Name)> spieler, bool ende)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);
            ArgumentNullException.ThrowIfNull(spieler);

            return spieler
                .OrderByDescending(s => ergebnis.Geschafft.GetValueOrDefault(s.Id))
                .ThenBy(s => s.Name, StringComparer.CurrentCulture)
                .Select(s => new ReaktionTafelZeile(
                    s.Name, HoeherTieferEvaluator.Describe(ergebnis, s.Id), ende && ergebnis.Gewinner.Contains(s.Id)))
                .ToList();
        }
    }
}
