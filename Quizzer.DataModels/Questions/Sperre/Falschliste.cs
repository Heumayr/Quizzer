namespace Quizzer.DataModels.Questions.Sperre
{
    /// <summary>
    /// Wer an dieser Frage gesperrt ist und bis wann (Spielmodus „Sperre statt Minuspunkte"). Geführt wird je Spieler, im Teamspiel
    /// bei Buzzerfragen je Team - der Schlüssel ist dann das Team. Ohne Oberfläche und ohne Server.
    /// <para>
    /// Eine falsche Antwort in Schritt n sperrt für den Rest von n und den ganzen Schritt n + 1; ab n + 2 ist wieder frei. Kommt vor
    /// der Auflösung kein Schritt n + 2 mehr, bleibt die Sperre bis zum Ende der Frage.
    /// </para>
    /// </summary>
    public sealed class Falschliste
    {
        private sealed class Eintrag
        {
            public required IReadOnlyList<Guid> Spieler { get; init; }

            /// <summary>Der Schritt, ab dem wieder frei ist; <c>null</c>: nicht diese, sondern die nächste Frage ist ausgesetzt.</summary>
            public required int? FreiAb { get; init; }

            /// <summary>Gespeichert: „ohne Wertung" auf der leeren Karte nimmt die Sperre nicht mehr zurück.</summary>
            public bool Gebucht { get; set; }
        }

        private readonly Dictionary<Guid, Eintrag> eintraege = [];
        private readonly HashSet<Guid> mitgebracht = [];

        /// <summary>Diese setzen wegen der vorigen Frage die ganze Frage aus.</summary>
        public void BringeMit(IEnumerable<Guid> spieler) => mitgebracht.UnionWith(spieler);

        /// <summary>Eine falsche Antwort an einer Buzzerfrage.</summary>
        /// <param name="schluessel">Der Spieler oder sein Team.</param>
        /// <param name="spieler">Wessen Telefone gesperrt werden.</param>
        /// <param name="schritt">Der Schritt, der gerade am Beamer steht.</param>
        public void FalschImSchritt(Guid schluessel, IReadOnlyList<Guid> spieler, int schritt)
            => eintraege[schluessel] = new Eintrag { Spieler = spieler, FreiAb = schritt + 2 };

        /// <summary>Eine falsche Antwort, wo alle zugleich antworten: ausgesetzt wird die nächste Frage, an dieser sperrt nichts.</summary>
        public void FalschFuerNaechsteFrage(Guid schluessel, IReadOnlyList<Guid> spieler)
            => eintraege[schluessel] = new Eintrag { Spieler = spieler, FreiAb = null };

        /// <summary>Die Bewertung „falsch" ist gespeichert.</summary>
        public void Buche(Guid schluessel)
        {
            if (eintraege.TryGetValue(schluessel, out var eintrag))
                eintrag.Gebucht = true;
        }

        /// <summary>Die Bewertung „falsch" gilt nicht mehr.</summary>
        /// <param name="auchGebucht">Bei „doch richtig" auch dann, wenn sie schon gespeichert war.</param>
        public void NimmZurueck(Guid schluessel, bool auchGebucht)
        {
            if (eintraege.TryGetValue(schluessel, out var eintrag) && (auchGebucht || !eintrag.Gebucht))
                eintraege.Remove(schluessel);
        }

        /// <summary>Die Spielleitung gibt frei - gleich, woher die Sperre kommt.</summary>
        public void GibFrei(Guid schluessel)
        {
            eintraege.Remove(schluessel);
            mitgebracht.Remove(schluessel);
        }

        /// <summary>Wer die nächste Frage aussetzt.</summary>
        public IReadOnlyCollection<Guid> FuerNaechsteFrage
            => eintraege.Values.Where(e => e.FreiAb == null).SelectMany(e => e.Spieler).ToHashSet();

        /// <param name="schritt">Der weiteste Schritt, der schon am Beamer stand.</param>
        /// <param name="letzter">Der letzte Schritt vor der Auflösung.</param>
        public IReadOnlyList<Sperrstand> Stand(int schritt, int letzter)
        {
            var stand = mitgebracht.Select(id => new Sperrstand(id, [id], Sperrgrund.VorigeFrage)).ToList();

            foreach (var (schluessel, eintrag) in eintraege)
            {
                if (GrundVon(eintrag.FreiAb, schritt, letzter) is { } grund)
                    stand.Add(new(schluessel, eintrag.Spieler, grund));
            }

            return stand;
        }

        private static Sperrgrund? GrundVon(int? freiAb, int schritt, int letzter) => freiAb switch
        {
            null => Sperrgrund.NaechsteFrage,
            { } ab when ab > letzter => Sperrgrund.BisZumEnde,
            { } ab when schritt >= ab => null,
            { } ab => schritt == ab - 1 ? Sperrgrund.DiesenSchritt : Sperrgrund.NaechstenSchritt,
        };
    }

    /// <summary>Warum und wie lange jemand noch gesperrt ist.</summary>
    public enum Sperrgrund
    {
        /// <summary>Noch für den nächsten Schritt.</summary>
        NaechstenSchritt,

        /// <summary>Der Schritt am Beamer ist der ausgesetzte.</summary>
        DiesenSchritt,

        /// <summary>Es kommt kein Schritt mehr, der wieder freigibt.</summary>
        BisZumEnde,

        /// <summary>Falsch bei der vorigen Frage - diese ist ausgesetzt.</summary>
        VorigeFrage,

        /// <summary>Falsch bei dieser Frage - ausgesetzt wird die nächste. Die Telefone sind jetzt nicht gesperrt.</summary>
        NaechsteFrage,
    }

    /// <summary>Eine wirksame Sperre.</summary>
    /// <param name="Schluessel">Spieler oder Team - damit gibt die Spielleitung frei.</param>
    public sealed record Sperrstand(Guid Schluessel, IReadOnlyList<Guid> Spieler, Sperrgrund Grund)
    {
        /// <summary>Ob die Telefone an dieser Frage gesperrt sind.</summary>
        public bool SperrtJetzt => Grund != Sperrgrund.NaechsteFrage;

        /// <summary>Der Satz für das Telefon.</summary>
        public string Telefonsatz(bool team) => (Grund, team) switch
        {
            (Sperrgrund.NaechstenSchritt, false) => "Falsche Antwort – den nächsten Schritt setzt du aus, danach bist du wieder dabei.",
            (Sperrgrund.NaechstenSchritt, true) => "Falsche Antwort – dein Team setzt den nächsten Schritt aus und ist danach wieder dabei.",
            (Sperrgrund.DiesenSchritt, false) => "Diesen Schritt setzt du aus – beim nächsten bist du wieder dabei.",
            (Sperrgrund.DiesenSchritt, true) => "Diesen Schritt setzt dein Team aus – beim nächsten seid ihr wieder dabei.",
            (Sperrgrund.BisZumEnde, false) => "Falsche Antwort – bei dieser Frage bist du gesperrt.",
            (Sperrgrund.BisZumEnde, true) => "Falsche Antwort – bei dieser Frage ist dein Team gesperrt.",
            _ => "Die letzte Antwort war falsch – diese Frage setzt du aus.",
        };

        /// <summary>Hinter dem Namen, für die Spielleitung.</summary>
        public string Dauertext => Grund switch
        {
            Sperrgrund.NaechstenSchritt => "auch für den nächsten Schritt",
            Sperrgrund.DiesenSchritt => "nur noch für diesen Schritt",
            Sperrgrund.BisZumEnde => "bis zum Ende der Frage",
            Sperrgrund.VorigeFrage => "wegen der vorigen Frage",
            _ => "setzt die nächste Frage aus",
        };
    }
}
