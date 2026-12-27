using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>Ein geprüfter Schritt des Assistenten: was er tut, in Worten aus dem Programm - nicht aus der KI.</summary>
    /// <param name="Hindernis">Warum er nicht geht; <c>null</c>, wenn er geht.</param>
    public sealed record Umbauschritt(
        KiSpielaktion Aktion, GameGridCoordinate? Zelle, GameGridCoordinate? Ziel, int Zahl, string Text, string Beschreibung, string? Hindernis = null)
    {
        /// <summary>Der Inhalt der Frage steht noch aus - ihn liefert ein eigener Aufruf.</summary>
        public bool BrauchtEntwurf => Hindernis == null && Aktion is KiSpielaktion.FrageAendern or KiSpielaktion.NeueFrage;
    }

    /// <summary>
    /// Vom Vorschlag der KI zum Umbau des Spielfelds (M81). Jeder Schritt wird gegen das echte Spielfeld geprüft und in eigenen
    /// Worten beschrieben: der Spielleiter hakt an, was wirklich geschieht, nicht, was die KI darüber sagt.
    /// </summary>
    public static class Spielumbau
    {
        private const int MaxUeberschrift = 60;

        /// <summary>Alle Schritte, die etwas ändern würden, in der Folge der KI. Was nicht geht, bleibt mit Grund stehen.</summary>
        public static IReadOnlyList<Umbauschritt> Plane(Game spiel, IEnumerable<KiSpielschritt> schritte)
        {
            ArgumentNullException.ThrowIfNull(spiel);

            var plan = new List<Umbauschritt>();
            var (verlegt, belegt) = (new HashSet<GameGridCoordinate>(), new HashSet<GameGridCoordinate>());

            foreach (var schritt in schritte)
            {
                var geplant = schritt.Aktion switch
                {
                    KiSpielaktion.Spielname => Spielname(spiel, schritt),
                    KiSpielaktion.Ueberschrift => Ueberschrift(spiel, schritt),
                    _ => AnZelle(spiel, schritt),
                };

                if (geplant == null)
                    continue;

                if (geplant is { Aktion: KiSpielaktion.Verlegen, Hindernis: null } && (!verlegt.Add(geplant.Zelle!) | !belegt.Add(geplant.Ziel!)))
                    geplant = geplant with { Hindernis = "Dieselbe Zelle kommt beim Verlegen zweimal vor." };

                plan.Add(geplant);
            }

            return plan;
        }

        private static Umbauschritt? Spielname(Game spiel, KiSpielschritt s)
            => s.Text is not { } name || name == spiel.Designation?.Trim()
                ? null
                : new(s.Aktion, null, null, 0, name, $"Spiel umbenennen: „{spiel.Designation?.Trim()}“ wird „{name}“");

        private static Umbauschritt? Ueberschrift(Game spiel, KiSpielschritt s)
        {
            if (s.Text is not { } text)
                return null;

            text = text.Length <= MaxUeberschrift ? text : text[..MaxUeberschrift].TrimEnd();
            var spalte = s.Spalte ?? 0;
            var bisher = SpielfeldFueller.Ueberschrift(spiel, spalte - 1);

            if (text == bisher)
                return null;

            return new(s.Aktion, null, null, spalte, text, $"Überschrift von Spalte {spalte}: {(bisher == null ? "neu" : $"„{bisher}“ wird")} „{text}“",
                spalte < 1 || spalte > spiel.Width ? "Diese Spalte gibt es nicht." : null);
        }

        private static Umbauschritt? AnZelle(Game spiel, KiSpielschritt s)
        {
            var (zelle, ziel) = (Zellkennung.Finde(spiel, s.Zelle), Zellkennung.Finde(spiel, s.Ziel));
            var (zahl, text) = (s.Zahl ?? 0, s.Text ?? string.Empty);

            Umbauschritt Schritt(string beschreibung, string? hindernis = null)
                => new(s.Aktion, zelle, ziel, zahl, text, beschreibung, hindernis ?? (zelle != null && Zellentausch.IsLocked(zelle) ? "Diese Zelle ist schon gespielt." : null));

            if (zelle == null)
                return Schritt($"{Aktionsname(s.Aktion)}: Zelle „{s.Zelle}“", "Diese Zelle gibt es nicht.");

            var ort = Zellkennung.Name(spiel, zelle);

            if (s.Aktion == KiSpielaktion.NeueFrage)
                return Schritt(zelle.HatFrage ? $"Neue Frage auf {ort}, statt {Name(zelle)}" : $"Neue Frage auf {ort}", text.Length == 0 ? "Es fehlt, worum es gehen soll." : null);

            if (!zelle.HatFrage)
                return Schritt($"{Aktionsname(s.Aktion)}: {ort}", "Auf dieser Zelle liegt keine Frage.");

            switch (s.Aktion)
            {
                case KiSpielaktion.Leeren:
                    return Schritt($"{Name(zelle)} vom Spielfeld nehmen ({ort}). In der Fragenliste bleibt sie.");

                case KiSpielaktion.Verlegen:
                    if (ziel == null)
                        return Schritt($"{Name(zelle)} verlegen", $"Die Zelle „{s.Ziel}“ gibt es nicht.");

                    return ReferenceEquals(zelle, ziel)
                        ? null
                        : Schritt($"{Name(zelle)} verlegen: von {ort} nach {Zellkennung.Name(spiel, ziel)}", Zellentausch.IsLocked(ziel) ? "Die Zielzelle ist schon gespielt." : null);

                case KiSpielaktion.Punkte:
                    zahl = Math.Clamp(zahl, 10, 5000);
                    return zahl == zelle.QuestionBase?.Points ? null : Schritt($"Grundpunkte von {Name(zelle)} ({ort}): {zelle.QuestionBase?.Points} wird {zahl}");

                case KiSpielaktion.Schwierigkeit:
                    return zahl == (int?)zelle.QuestionBase?.Difficulty
                        ? null
                        : Schritt($"Schwierigkeit von {Name(zelle)} ({ort}): Stufe {(int?)zelle.QuestionBase?.Difficulty} wird {zahl}",
                            Enum.IsDefined(typeof(Difficulty), zahl) ? null : "Diese Stufe gibt es nicht.");

                case KiSpielaktion.FrageAendern:
                    return Schritt($"{Name(zelle)} ändern ({ort})",
                        text.Length == 0 ? "Es fehlt, was anders werden soll."
                        : zelle.QuestionBase is { } frage && !KiFragenleser.Kennt(frage.Typ) ? "Ein Minispiel kann die KI nicht ändern." : null);

                default:
                    return Schritt($"{Aktionsname(s.Aktion)}: {ort}", "Das kann diese Fassung von Quizzer nicht.");
            }
        }

        private static string Aktionsname(KiSpielaktion aktion) => aktion switch
        {
            KiSpielaktion.Verlegen => "Frage verlegen",
            KiSpielaktion.Leeren => "Frage wegnehmen",
            KiSpielaktion.Punkte => "Punkte ändern",
            KiSpielaktion.Schwierigkeit => "Schwierigkeit ändern",
            KiSpielaktion.FrageAendern => "Frage ändern",
            KiSpielaktion.NeueFrage => "Neue Frage",
            _ => "Unbekannter Schritt",
        };

        private static string Name(GameGridCoordinate zelle)
            => zelle.QuestionBase?.Designation?.Trim() is { Length: > 0 } name ? $"„{name}“" : "die Frage";

        /// <summary>
        /// Legt Fragen um. Alle Angaben meinen den Stand davor; wer verdrängt wird, rückt auf die frei gewordene Zelle - so geht
        /// auch dann keine Frage verloren, wenn der Spielleiter nur einen Teil der Schritte anhakt.
        /// </summary>
        /// <returns>Die geänderten Zellen.</returns>
        public static IReadOnlyCollection<GameGridCoordinate> Verlege(IEnumerable<(GameGridCoordinate Von, GameGridCoordinate Nach)> zuege)
        {
            var liegtAuf = new Dictionary<GameGridCoordinate, GameGridCoordinate>();
            var herkunft = new Dictionary<GameGridCoordinate, GameGridCoordinate>();
            var geaendert = new HashSet<GameGridCoordinate>();

            foreach (var (von, nach) in zuege)
            {
                var jetzt = liegtAuf.GetValueOrDefault(von, von);

                if (!Zellentausch.Move(jetzt, nach))
                    continue;

                var verdraengt = herkunft.GetValueOrDefault(nach, nach);
                (liegtAuf[von], liegtAuf[verdraengt]) = (nach, jetzt);
                (herkunft[nach], herkunft[jetzt]) = (von, verdraengt);
                geaendert.Add(jetzt);
                geaendert.Add(nach);
            }

            return geaendert;
        }

        /// <summary>Hält fest, was auf den Zellen liegt, und liefert den Weg zurück - für den Fall, dass das Speichern scheitert.</summary>
        public static Action Merke(IEnumerable<GameGridCoordinate> zellen)
        {
            var stand = zellen.Select(z => (Zelle: z, z.QuestionBase, z.QuestionBaseId, z.SpecialRule, z.SpecialRuleAnnounced, z.SpecialRuleShare, z.SpecialRuleVariant)).ToList();

            return () =>
            {
                foreach (var s in stand)
                {
                    (s.Zelle.QuestionBase, s.Zelle.QuestionBaseId) = (s.QuestionBase, s.QuestionBaseId);
                    (s.Zelle.SpecialRule, s.Zelle.SpecialRuleAnnounced) = (s.SpecialRule, s.SpecialRuleAnnounced);
                    (s.Zelle.SpecialRuleShare, s.Zelle.SpecialRuleVariant) = (s.SpecialRuleShare, s.SpecialRuleVariant);
                    s.Zelle.CalculateAndSetCurrentPoints();
                }
            };
        }

        /// <summary>
        /// Die Bitte um eine neue Frage für eine Zelle, als Notizen formuliert: Fragetyp und Wünsche stehen im Text des Schritts,
        /// die Spalte und die Punkte steuert das Programm bei.
        /// </summary>
        public static KiEntwurfAnfrage NeueFrage(Game spiel, Umbauschritt schritt)
        {
            var zelle = schritt.Zelle!;
            var kopf = SpielfeldFueller.Ueberschrift(spiel, zelle.X);
            var andere = spiel.GameGridCoordinates.Where(c => c.X == zelle.X).Select(c => c.QuestionBase?.Designation?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();

            var notizen = new List<string> { schritt.Text, $"Ungefähr {KiLuecken.Zielpunkte(spiel, zelle)} Punkte. Keine Aufdeckfrage, es gibt kein Bild." };

            if (kopf != null)
                notizen.Add($"Die Frage steht in der Spalte „{kopf}“.");

            if (andere.Count > 0)
                notizen.Add($"Diese Fragen gibt es dort schon, bitte eine andere: {string.Join("; ", andere)}.");

            var text = string.Join("\n", notizen);
            return new KiEntwurfAnfrage { Thema = text.Length <= KiEntwurfAnfrage.MaxNotizen ? text : text[..KiEntwurfAnfrage.MaxNotizen], AusNotizen = true };
        }
    }
}
