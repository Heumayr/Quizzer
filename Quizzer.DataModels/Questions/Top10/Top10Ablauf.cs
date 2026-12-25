namespace Quizzer.DataModels.Questions.Top10
{
    /// <summary>Was aus einer Nennung geworden ist.</summary>
    public enum Top10Urteil
    {
        /// <summary>Steht auf der Liste und ist jetzt aufgedeckt.</summary>
        Treffer,

        /// <summary>Steht darauf, war aber schon dran - derselbe Spieler nennt etwas anderes.</summary>
        SchonGenannt,

        /// <summary>Steht nicht darauf - ausgeschieden.</summary>
        Daneben,
    }

    /// <summary>Ein Platz der Liste, wie ihn Beamer und Spielleitung zeigen.</summary>
    public sealed record Top10Platz(int Nummer, string Name, bool Offen, Guid? Von);

    /// <summary>
    /// „Top 10" (M54), ohne Oberfläche: wer an der Reihe ist, was schon aufgedeckt ist und wer noch dabei ist. Es endet, wenn
    /// die Liste voll ist, niemand mehr übrig ist - oder nur noch einer, der auch selbst getroffen hat: sonst gewänne der Letzte
    /// in der Reihe, ohne je etwas genannt zu haben.
    /// </summary>
    public sealed class Top10Ablauf
    {
        private sealed record Stand(int Zug, IReadOnlyList<Guid> Dabei, IReadOnlyDictionary<int, Guid> Aufgedeckt);

        private readonly IReadOnlyList<Begriff> liste;
        private readonly Stack<Stand> verlauf = new();
        private Stand stand;

        public Top10Ablauf(IReadOnlyList<Begriff> liste, IReadOnlyList<Guid> reihenfolge)
        {
            this.liste = liste;
            Teilnehmer = [.. reihenfolge.Distinct()];
            stand = new Stand(0, Teilnehmer, new Dictionary<int, Guid>());
        }

        /// <summary>Alle, die angefangen haben, in der Reihenfolge der Züge.</summary>
        public IReadOnlyList<Guid> Teilnehmer { get; }

        /// <summary>Wer noch dabei ist.</summary>
        public IReadOnlyList<Guid> Dabei => stand.Dabei;

        public bool Beendet => stand.Dabei.Count == 0 || stand.Aufgedeckt.Count >= liste.Count
            || (stand.Dabei.Count == 1 && Teilnehmer.Count > 1 && stand.Aufgedeckt.Values.Contains(stand.Dabei[0]));

        /// <summary>Wer jetzt nennt; <c>null</c> nach dem Ende.</summary>
        public Guid? AnDerReihe => Beendet ? null : stand.Dabei[stand.Zug % stand.Dabei.Count];

        /// <summary>Wer am Ende übrig ist; vorher leer. Ist die Liste voll, gewinnen alle, die noch dabei sind.</summary>
        public IReadOnlyList<Guid> Sieger => Beendet ? stand.Dabei : [];

        public bool KannZurueck => verlauf.Count > 0;

        public IReadOnlyList<Top10Platz> Plaetze
            => liste.Select((b, i) => new Top10Platz(i + 1, b.Name, stand.Aufgedeckt.ContainsKey(i),
                stand.Aufgedeckt.TryGetValue(i, out var von) ? von : null)).ToList();

        /// <summary>Wie viele Begriffe dieser Spieler getroffen hat.</summary>
        public int TrefferVon(Guid spieler) => stand.Aufgedeckt.Values.Count(id => id == spieler);

        /// <summary>Wertet eine Nennung dessen, der an der Reihe ist; <c>null</c> nach dem Ende.</summary>
        public Top10Urteil? Nenne(string? tipp)
        {
            if (AnDerReihe == null)
                return null;

            // Erst die offenen: „Georgien" darf nicht an einem aufgedeckten, ähnlich geschriebenen Begriff hängenbleiben.
            var offene = liste.Where((_, i) => !stand.Aufgedeckt.ContainsKey(i));

            if (Antwortvergleich.Finde(tipp, offene) is { } treffer)
            {
                DeckeAuf(IndexVon(treffer) + 1);
                return Top10Urteil.Treffer;
            }

            if (Antwortvergleich.Finde(tipp, liste) != null)
                return Top10Urteil.SchonGenannt;

            ScheideAus();
            return Top10Urteil.Daneben;
        }

        /// <summary>Die Spielleitung lässt gelten: der Platz geht an den, der an der Reihe ist.</summary>
        public bool DeckeAuf(int nummer)
        {
            var index = nummer - 1;

            if (AnDerReihe is not { } spieler || index < 0 || index >= liste.Count || stand.Aufgedeckt.ContainsKey(index))
                return false;

            Setze(stand with
            {
                Zug = (stand.Zug + 1) % stand.Dabei.Count,
                Aufgedeckt = new Dictionary<int, Guid>(stand.Aufgedeckt) { [index] = spieler },
            });
            return true;
        }

        /// <summary>Daneben, gepasst oder zu lange überlegt: wer an der Reihe ist, scheidet aus.</summary>
        public bool ScheideAus()
        {
            if (AnDerReihe is not { } spieler)
                return false;

            var dabei = stand.Dabei.Where(id => id != spieler).ToList();
            Setze(stand with { Zug = dabei.Count == 0 ? 0 : (stand.Zug % stand.Dabei.Count) % dabei.Count, Dabei = dabei });
            return true;
        }

        /// <summary>Nimmt den letzten Zug zurück - etwa wenn eine richtige Antwort anders geschrieben war.</summary>
        public bool NimmZurueck()
        {
            if (!verlauf.TryPop(out var vorher))
                return false;

            stand = vorher;
            return true;
        }

        private void Setze(Stand neu)
        {
            verlauf.Push(stand);
            stand = neu;
        }

        private int IndexVon(Begriff begriff)
        {
            for (var i = 0; i < liste.Count; i++)
            {
                if (ReferenceEquals(liste[i], begriff))
                    return i;
            }

            return -1;
        }

        /// <summary>Die Sitzreihenfolge, gedreht: es beginnt, wer am wenigsten Punkte hat.</summary>
        public static IReadOnlyList<Guid> Zugfolge(IReadOnlyList<(Guid Id, int Stand)> spieler)
        {
            if (spieler.Count == 0)
                return [];

            var kleinster = spieler.Min(s => s.Stand);
            var beginn = spieler.TakeWhile(s => s.Stand != kleinster).Count();

            return spieler.Skip(beginn).Concat(spieler.Take(beginn)).Select(s => s.Id).ToList();
        }
    }
}
