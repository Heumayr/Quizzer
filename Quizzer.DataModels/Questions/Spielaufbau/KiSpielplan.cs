using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>Wie schwer das Spiel wird: von welcher Stufe oben bis zu welcher unten.</summary>
    public enum KiNiveau
    {
        Leicht,
        Gemischt,
        Schwer,
    }

    /// <summary>Was ein ganzes Spiel ausmacht, bevor die KI es füllt (M80).</summary>
    public sealed record KiSpielauftrag(string Name, IReadOnlyList<KiSpielthema> Themen, int Reihen)
    {
        /// <summary>Reihe 1 bringt einmal so viel, Reihe 2 zweimal.</summary>
        public int Punkteschritt { get; init; } = 100;

        public KiNiveau Niveau { get; init; } = KiNiveau.Gemischt;

        public IReadOnlyList<QuestionType> Typen { get; init; } = KiSpielplan.Vorgabetypen;

        public bool Bilder { get; init; } = true;

        /// <summary>Für wen, welcher Ton - gilt für alle Spalten.</summary>
        public string Wuensche { get; init; } = string.Empty;
    }

    /// <summary>Eine Zelle, die eine Frage bekommen soll; <paramref name="X"/> und <paramref name="Y"/> ab 0.</summary>
    public sealed record KiZellenplan(int X, int Y, KiSpielthema Thema, KiReihe Reihe);

    /// <summary>
    /// Vom Auftrag zu den Anfragen an die KI (M80): Punkte, Schwierigkeit und Fragetyp je Zelle festlegen, die
    /// Entwürfe ihren Reihen zuordnen. Ohne Netz und ohne Datenbank.
    /// </summary>
    public static class KiSpielplan
    {
        public const int MaxThemen = 12;
        public const int MaxReihen = 10;
        public const int MaxWuensche = 500;
        public const int MaxPunkteschritt = 1000;

        private const int MaxThema = 400;

        /// <summary>
        /// Der Wechsel der Fragetypen. Buzzerfrage und Multiple Choice stehen doppelt, denn sie tragen den Abend; was länger
        /// dauert, kommt einmal vor.
        /// </summary>
        private static readonly QuestionType[] Folge =
        [
            QuestionType.MultipleChoice, QuestionType.Default, QuestionType.Reveal, QuestionType.Appreciate, QuestionType.Properties,
            QuestionType.Default, QuestionType.FreeText, QuestionType.MultipleChoice, QuestionType.Ordering, QuestionType.TrueFalse,
            QuestionType.Matching, QuestionType.TopList,
        ];

        /// <summary>Alles, was die KI entwerfen kann.</summary>
        public static IReadOnlyList<QuestionType> Vorgabetypen { get; } =
            QuestionTypeProfiles.All.Where(p => p.KiCanDraft).Select(p => p.Typ).ToList();

        /// <summary>Was am Auftrag nicht geht - oder <c>null</c>.</summary>
        public static string? Problem(KiSpielauftrag auftrag)
        {
            ArgumentNullException.ThrowIfNull(auftrag);

            if (string.IsNullOrWhiteSpace(auftrag.Name))
                return "Das Spiel braucht einen Namen.";

            if (auftrag.Themen.Count == 0)
                return "Mindestens ein Thema eintragen.";

            if (auftrag.Themen.Count > MaxThemen)
                return $"Es gehen höchstens {MaxThemen} Themen.";

            if (auftrag.Reihen is < 1 or > MaxReihen)
                return $"Es gehen 1 bis {MaxReihen} Reihen.";

            if (auftrag.Punkteschritt is < 10 or > MaxPunkteschritt)
                return $"Je Reihe gehen 10 bis {MaxPunkteschritt} Punkte.";

            if (auftrag.Wuensche.Length > MaxWuensche)
                return $"Die Wünsche sind zu lang, es gehen {MaxWuensche} Zeichen.";

            return !HatTypen(auftrag)
                ? "Mindestens einen Fragetyp ankreuzen. Aufdeckfragen brauchen die Bildersuche."
                : null;
        }

        /// <summary>Ob nach dem Abwählen noch ein Fragetyp bleibt - ohne Bilder fällt die Aufdeckfrage weg.</summary>
        public static bool HatTypen(KiSpielauftrag auftrag) => Folgefuer(auftrag).Count > 0;

        /// <summary>Die Fragetypen in ihrem Wechsel; ohne Bildersuche gibt es keine Aufdeckfragen.</summary>
        private static List<QuestionType> Folgefuer(KiSpielauftrag auftrag)
            => Folge.Where(t => auftrag.Typen.Contains(t) && (auftrag.Bilder || t != QuestionType.Reveal)).ToList();

        /// <summary>Alle Zellen, spaltenweise von oben nach unten.</summary>
        public static IReadOnlyList<KiZellenplan> Plane(KiSpielauftrag auftrag)
        {
            if (Problem(auftrag) is { } problem)
                throw new ArgumentException(problem, nameof(auftrag));

            return
            [
                .. from x in Enumerable.Range(0, auftrag.Themen.Count)
                   from y in Enumerable.Range(0, auftrag.Reihen)
                   select new KiZellenplan(x, y, auftrag.Themen[x], new KiReihe
                   {
                       Nummer = y + 1,
                       Punkte = (y + 1) * auftrag.Punkteschritt,
                       Schwierigkeit = Schwierigkeit(auftrag.Niveau, y, auftrag.Reihen),
                       Typ = Typ(auftrag, x, y),
                   }),
            ];
        }

        /// <summary>Welcher Fragetyp an diese Stelle passt, damit sich die Arten übers ganze Feld mischen.</summary>
        public static QuestionType Typ(KiSpielauftrag auftrag, int x, int y)
        {
            var folge = Folgefuer(auftrag);
            return folge[(x * Versatz(folge.Count, auftrag.Reihen) + y) % folge.Count];
        }

        /// <summary>
        /// Um wie viel die Folge je Spalte weiterrückt. Teilerfremd zur Länge, damit jeder Typ in jede Reihe kommt; nahe an der
        /// Spaltenhöhe, damit die nächste Spalte mit neuen Typen beginnt.
        /// </summary>
        private static int Versatz(int laenge, int reihen)
        {
            if (laenge < 3)
                return 1;

            return Enumerable.Range(1, laenge - 1)
                .Where(v => (int)System.Numerics.BigInteger.GreatestCommonDivisor(v, laenge) == 1)
                .OrderBy(v => Math.Abs(v - reihen % laenge))
                .First();
        }

        internal static int Schwierigkeit(KiNiveau niveau, int y, int reihen)
        {
            var (von, bis) = niveau switch
            {
                KiNiveau.Leicht => (1, 4),
                KiNiveau.Schwer => (4, 10),
                _ => (1, 8),
            };

            return reihen == 1 ? (von + bis) / 2 : (int)Math.Round(von + (double)y / (reihen - 1) * (bis - von), MidpointRounding.AwayFromZero);
        }

        /// <summary>Die Zellen einer Spalte in möglichst gleich großen Portionen, wie sie ein Aufruf schafft.</summary>
        public static IEnumerable<T[]> Portionen<T>(IReadOnlyCollection<T> zellen)
        {
            var portionen = Aufrufe(zellen.Count);
            return portionen == 0 ? [] : zellen.Chunk((zellen.Count + portionen - 1) / portionen);
        }

        /// <summary>Wie viele Aufrufe der KI so viele Zellen einer Spalte brauchen.</summary>
        public static int Aufrufe(int zellen) => (zellen + KiEntwurfAnfrage.MaxAnzahl - 1) / KiEntwurfAnfrage.MaxAnzahl;

        /// <summary>Die Anfrage für eine Portion einer Spalte.</summary>
        /// <param name="auftrag">Der Auftrag für das ganze Spiel.</param>
        /// <param name="zellen">Zellen derselben Spalte, höchstens <see cref="KiEntwurfAnfrage.MaxAnzahl"/>.</param>
        /// <param name="vorhanden">Fragen, die nicht noch einmal kommen sollen - die wichtigsten zuerst.</param>
        /// <param name="ohneBildfragen">Kein Entwurf darf ein Bild zum Beantworten brauchen: beim ersten Mal war keines zu finden.</param>
        public static KiEntwurfAnfrage Anfrage(
            KiSpielauftrag auftrag, IReadOnlyList<KiZellenplan> zellen, IEnumerable<string> vorhanden, bool ohneBildfragen = false)
        {
            ArgumentOutOfRangeException.ThrowIfZero(zellen.Count);

            var thema = zellen[0].Thema;
            var typen = Folgefuer(auftrag).Distinct().Where(t => !ohneBildfragen || t != QuestionType.Reveal).ToList();
            var wuensche = auftrag.Wuensche.Trim();

            if (ohneBildfragen)
                wuensche = $"{wuensche} Jede Frage muss sich ohne Bild beantworten lassen.".Trim();

            return new KiEntwurfAnfrage
            {
                Thema = Kappe(thema.Hinweis.Length == 0 ? thema.Titel : $"{thema.Titel}: {thema.Hinweis}", MaxThema),
                Anzahl = zellen.Count,
                Wuensche = wuensche.Length == 0 ? null : wuensche,
                BilderSuchen = auftrag.Bilder,
                Spielfeld = new KiSpielfeld
                {
                    Reihen = [.. zellen.Select(z => typen.Contains(z.Reihe.Typ ?? QuestionType.Reveal) ? z.Reihe : OhneTyp(z.Reihe))],
                    Typen = typen,
                    AndereThemen = [.. auftrag.Themen.Where(t => t.Titel != thema.Titel).Select(t => Kappe(t.Titel, KiSpielfeld.MaxZeichen)).Take(KiSpielfeld.MaxAndereThemen)],
                    Vorhanden = [.. vorhanden.Select(v => Kappe(v, KiSpielfeld.MaxZeichen)).Where(v => v.Length > 0).Distinct().Take(KiSpielfeld.MaxVorhanden)],
                },
            };
        }

        private static KiReihe OhneTyp(KiReihe r) => new() { Nummer = r.Nummer, Punkte = r.Punkte, Schwierigkeit = r.Schwierigkeit };

        /// <summary>
        /// Welcher Entwurf auf welche Zelle kommt: nach der genannten Reihe, sonst der Reihe nach. Ein Server vor M80 nennt keine.
        /// Punkte und Schwierigkeit gibt die Zelle vor.
        /// </summary>
        public static IReadOnlyList<(KiZellenplan Zelle, KiFrageEntwurf Entwurf)> Ordne(
            IReadOnlyList<KiZellenplan> zellen, IReadOnlyList<KiFrageEntwurf> entwuerfe)
        {
            var frei = zellen.OrderBy(z => z.Y).ToList();
            var paare = new List<(KiZellenplan, KiFrageEntwurf)>();
            var rest = new List<KiFrageEntwurf>();

            foreach (var entwurf in entwuerfe)
            {
                if (frei.FirstOrDefault(z => z.Reihe.Nummer == entwurf.Reihe) is not { } zelle)
                {
                    rest.Add(entwurf);
                    continue;
                }

                frei.Remove(zelle);
                paare.Add((zelle, entwurf));
            }

            paare.AddRange(frei.Zip(rest));

            foreach (var (zelle, entwurf) in paare)
            {
                entwurf.Punkte = zelle.Reihe.Punkte;
                entwurf.Schwierigkeit = zelle.Reihe.Schwierigkeit;
            }

            return paare;
        }

        /// <summary>
        /// Das fertige Spiel im Speicher. Auf dem Feld stehen genau die bestellten Punkte: die Schwierigkeit zählt hier nicht noch
        /// einmal mit, sie steckt schon in der Reihe.
        /// </summary>
        public static Game Spiel(KiSpielauftrag auftrag, IEnumerable<(KiZellenplan Zelle, QuestionBase Frage)> fragen)
        {
            var spiel = Spielentwurf.Leer(auftrag.Name, auftrag.Themen.Select(t => t.Titel).ToList(), auftrag.Reihen);
            spiel.DifficultyMultiplier = 0;
            spiel.DifficultyMinusMultiplier = 0;

            foreach (var (plan, frage) in fragen)
            {
                frage.MinusPoints = frage.MinusPoints == 0 ? 0 : plan.Reihe.Punkte / 2;
                frage.Points = plan.Reihe.Punkte;

                var zelle = spiel.GameGridCoordinates.Single(c => c.X == plan.X && c.Y == plan.Y);
                zelle.QuestionBaseId = frage.Id;
                zelle.QuestionBase = frage;
            }

            spiel.CalculateAndSetCurrentPoints();
            return spiel;
        }

        internal static string Kappe(string text, int laenge)
        {
            var t = text.Trim();
            return t.Length <= laenge ? t : t[..laenge].TrimEnd();
        }
    }
}
