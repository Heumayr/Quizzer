namespace Quizzer.DataModels.Questions.Minispiele
{
    /// <summary>
    /// Eine geratene Angabe bei „Wer von uns?“ (M53). <b>Ohne ihren Text:</b> was die Leute ueber sich verraten, bleibt im Speicher des
    /// Buzzer-Servers und kommt weder in eine Wertung noch in einen Grund - beides landet in der Datenbank.
    /// </summary>
    /// <param name="Autor">Von wem die Angabe ist.</param>
    /// <param name="Tipps">Je Mitspieler, wen er vermutet; der Tipp des Autors ist Tarnung und zaehlt nicht.</param>
    public sealed record WerVonUnsRunde(Guid Autor, IReadOnlyDictionary<Guid, Guid> Tipps)
    {
        public bool Erkannt(Guid spieler) => spieler != Autor && Tipps.TryGetValue(spieler, out var tipp) && tipp == Autor;

        /// <summary>Jemand hat geraten, aber niemand lag richtig.</summary>
        public bool Unerkannt => Tipps.Keys.Any(id => id != Autor) && !Tipps.Keys.Any(Erkannt);
    }

    /// <summary>Was „Wer von uns?“ ueber alle gespielten Angaben ergeben hat.</summary>
    /// <param name="Runden">Die geratenen Angaben.</param>
    /// <param name="Topf">Was ein richtiger Tipp und was eine unerkannte Angabe bringt.</param>
    /// <param name="Vorschlaege">Die Punkte je Spieler mit Grund (E1).</param>
    public sealed record WerVonUnsErgebnis(
        IReadOnlyList<WerVonUnsRunde> Runden, int Topf, IReadOnlyDictionary<Guid, Punktevorschlag> Vorschlaege)
    {
        public int ErkanntVon(Guid spieler) => Runden.Count(r => r.Erkannt(spieler));

        public bool BliebUnerkannt(Guid spieler) => Runden.Any(r => r.Autor == spieler && r.Unerkannt);
    }

    /// <summary>
    /// „Wer von uns?“ (M53): der Topf ist <c>Feldpunkte / Angaben</c>. Ihn bringt jeder richtige Tipp - und die eigene Angabe, wenn
    /// niemand sie erkennt. So lohnt es sich, etwas Ueberraschendes zu verraten, und wer alles schafft, kommt auf die Feldpunkte.
    /// </summary>
    public static class WerVonUnsEvaluator
    {
        /// <summary>Hoechstlaenge einer Angabe - wie am Telefon.</summary>
        public const int MaxZeichen = 120;

        /// <param name="angaben">So viele Angaben gab es - der Topf haengt daran, nicht an den gespielten.</param>
        public static WerVonUnsErgebnis Werte(IReadOnlyList<WerVonUnsRunde> runden, int angaben, int feldpunkte, Kontostaende konten)
        {
            ArgumentNullException.ThrowIfNull(runden);
            ArgumentNullException.ThrowIfNull(konten);

            var topf = ErklaerbaerEvaluator.Topf(feldpunkte, angaben);
            var roh = new WerVonUnsErgebnis(runden, topf, new Dictionary<Guid, Punktevorschlag>());
            var vorschlaege = new Dictionary<Guid, Punktevorschlag>();

            foreach (var id in runden.SelectMany(r => r.Tipps.Keys.Append(r.Autor)).Distinct())
            {
                var punkte = konten.Kappe(id, topf * (roh.ErkanntVon(id) + (roh.BliebUnerkannt(id) ? 1 : 0)));

                if (punkte != 0)
                    vorschlaege[id] = new(punkte, $"Wer von uns?: {Describe(roh, id)} {Punkteanteil.Text(punkte)}");
            }

            return roh with { Vorschlaege = vorschlaege };
        }

        /// <summary>„2 erkannt, selbst unerkannt“ - fuer Beamer, Spielerkarte und Grund dieselben Worte.</summary>
        public static string Describe(WerVonUnsErgebnis ergebnis, Guid spieler)
        {
            ArgumentNullException.ThrowIfNull(ergebnis);

            return $"{ergebnis.ErkanntVon(spieler)} erkannt" + (ergebnis.BliebUnerkannt(spieler) ? ", selbst unerkannt" : string.Empty);
        }
    }
}
