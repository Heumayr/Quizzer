namespace Quizzer.DataModels.Questions.Minispiele
{
    /// <summary>Eine angenommene Abgabe beim Hochstapler oder bei „Wer von uns?“ (M53) - ohne Inhalt, der bleibt am Server.</summary>
    /// <param name="Phase">1 = bereit bzw. Angabe geschrieben, ab 2 = abgestimmt bzw. getippt.</param>
    public sealed record PhasenAbgabe(int Phase);

    /// <summary>Eine zu Ende gespielte Runde Hochstapler (M53).</summary>
    /// <param name="Hochstapler">Wer den Begriff nicht kannte.</param>
    /// <param name="Begriff">Der Begriff, den alle anderen sahen.</param>
    /// <param name="Stimmen">Je Waehler, wen er verdaechtigt.</param>
    public sealed record HochstaplerRunde(Guid Hochstapler, string Begriff, IReadOnlyDictionary<Guid, Guid> Stimmen)
    {
        public int StimmenFuer(Guid spieler) => Stimmen.Values.Count(s => s == spieler);

        /// <summary>Entlarvt ist er nur, wenn er allein die meisten Stimmen hat - bei Gleichstand kommt er davon.</summary>
        public bool Entlarvt
        {
            get
            {
                var gegen = StimmenFuer(Hochstapler);
                return gegen > 0 && Stimmen.Values.Where(s => s != Hochstapler).GroupBy(s => s).All(g => g.Count() < gegen);
            }
        }

        /// <summary>Ob dieser Spieler den Hochstapler erkannt hat - der Hochstapler selbst nie.</summary>
        public bool Erkannt(Guid spieler)
            => spieler != Hochstapler && Stimmen.TryGetValue(spieler, out var verdacht) && verdacht == Hochstapler;
    }

    /// <summary>Was der Hochstapler ergeben hat.</summary>
    public sealed record HochstaplerErgebnis(HochstaplerRunde Runde, IReadOnlyDictionary<Guid, Punktevorschlag> Vorschlaege);

    /// <summary>
    /// Der Hochstapler (M53): wer ihn erkennt, bekommt die Feldpunkte - auch wenn die anderen danebenliegen. Er selbst bekommt sie,
    /// wenn er nicht entlarvt wird. Hat niemand abgestimmt, bekommt niemand etwas.
    /// </summary>
    public static class HochstaplerEvaluator
    {
        public static HochstaplerErgebnis Werte(HochstaplerRunde runde, int feldpunkte, Kontostaende konten)
        {
            ArgumentNullException.ThrowIfNull(runde);
            ArgumentNullException.ThrowIfNull(konten);

            var gewinner = runde.Stimmen.Keys.Where(runde.Erkannt).ToList();

            if (runde.Stimmen.Count > 0 && !runde.Entlarvt)
                gewinner.Add(runde.Hochstapler);

            var vorschlaege = new Dictionary<Guid, Punktevorschlag>();

            foreach (var id in gewinner)
            {
                var punkte = konten.Kappe(id, feldpunkte);

                if (punkte != 0)
                    vorschlaege[id] = new(punkte, $"Hochstapler: {Describe(runde, id)} {Punkteanteil.Text(punkte)}");
            }

            return new(runde, vorschlaege);
        }

        /// <summary>Was dieser Spieler getan hat - fuer Beamer, Spielerkarte und Grund dieselben Worte.</summary>
        public static string Describe(HochstaplerRunde runde, Guid spieler)
        {
            ArgumentNullException.ThrowIfNull(runde);

            return spieler == runde.Hochstapler ? (runde.Entlarvt ? "Hochstapler – entlarvt" : "Hochstapler – nicht entlarvt")
                : runde.Erkannt(spieler) ? "hat ihn erkannt"
                : runde.Stimmen.ContainsKey(spieler) ? "lag daneben" : "keine Stimme";
        }

        /// <summary>Nach der Wahl am Beamer: wer wie viele Stimmen bekam und von wem.</summary>
        public static IReadOnlyList<string> Aufloesung(HochstaplerRunde runde, Func<Guid, string> name)
        {
            ArgumentNullException.ThrowIfNull(runde);
            ArgumentNullException.ThrowIfNull(name);

            return runde.Stimmen
                .GroupBy(s => s.Value)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => name(g.Key), StringComparer.CurrentCulture)
                .Select(g => $"{name(g.Key)} – {g.Count()} {(g.Count() == 1 ? "Stimme" : "Stimmen")}: "
                             + string.Join(", ", g.Select(s => name(s.Key)).OrderBy(n => n, StringComparer.CurrentCulture)))
                .ToList();
        }
    }
}
