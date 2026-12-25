using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using System.Text.Json;

namespace LocalBuzzer.Service.Base.States.Minispiele
{
    /// <summary>Was das Telefon bei der Farbfolge abgibt: eine ganze nachgetippte Folge. Feldnamen = <c>farbfolge.js</c>.</summary>
    public sealed class ColorSequencePayload
    {
        /// <summary>Wie lang die gezeigte Folge war - eine andere als die laufende wird verworfen.</summary>
        public int Length { get; set; }

        /// <summary>Die Farben in der getippten Reihenfolge, je 0 bis <see cref="FarbfolgeEvaluator.Farben"/> - 1.</summary>
        public List<int>? Colors { get; set; }
    }

    /// <summary>Was ein Telefon bei der Farbfolge sieht - seine laufende Folge, nie die Farben danach.</summary>
    public sealed class ColorSequenceClientInfo
    {
        public int DurationSeconds { get; set; }

        /// <summary>So viel Zeit bleibt an der Serveruhr, gemessen beim Versand; <c>null</c> ausserhalb der Runde.</summary>
        public int? RemainingMs { get; set; }

        /// <summary>So lang ist die laufende Folge; 0 ausserhalb der Runde und im Countdown.</summary>
        public int Length { get; set; }

        /// <summary>Die laufende Folge - erst nach dem Countdown und nur, solange dieses Telefon spielt.</summary>
        public List<int> Sequence { get; set; } = new();

        /// <summary>So lange zeigt das Telefon jede Farbe.</summary>
        public int StepMs { get; set; }

        /// <summary>Die laengste eigene Folge.</summary>
        public int OwnLength { get; set; }

        /// <summary>Erst am Ende: ob dieser Spieler gewonnen hat.</summary>
        public bool IsWinner { get; set; }

        public List<string> WinnerNames { get; set; } = new();

        public int WinnerLength { get; set; }
    }

    /// <summary>
    /// Die Farbfolge am Server (M53): je Runde eine Folge fuer alle, jeder in seinem Tempo. Das Telefon bekommt nur, was es zeigen
    /// muss; ob das Nachgetippte stimmt, prueft dieser Server. Schneller, als die Folge gezeigt wird, kann sie niemand nachtippen -
    /// so eine Abgabe zaehlt nicht. Die Runde schliesst die Fristwache, frueher nur, wenn alle fertig sind.
    /// </summary>
    public sealed class ColorSequenceRules : IMinigameHiddenStartRules
    {
        private readonly MinigameRulesContext kontext;
        private readonly TimeSpan vorlauf;
        private readonly TimeSpan dauer;
        private readonly int schrittMs;
        private int[] folge = [];
        private TimeSpan start;
        private bool laeuft;
        private Dictionary<Guid, Merker> laufend = new();
        private Dictionary<Guid, FarbfolgeStand> gezaehlt = new();

        public ColorSequenceRules(MinigameSetup setup, MinigameRulesContext kontext)
        {
            ArgumentNullException.ThrowIfNull(setup);
            this.kontext = kontext;
            vorlauf = TimeSpan.FromSeconds(Math.Max(0, setup.CountdownSeconds));
            dauer = TimeSpan.FromSeconds(Math.Max(1, setup.DurationSeconds));
            schrittMs = FarbfolgeEvaluator.SchrittMs(setup.Variant);
        }

        public MinigameKind Kind => MinigameKind.ColorSequence;

        public IReadOnlyDictionary<Guid, object> CurrentSubmissions => laufend.ToDictionary(m => m.Key, m => (object)m.Value.Stand);

        /// <summary>Seit wann gespielt wird; im Vorlauf negativ.</summary>
        private TimeSpan Laufzeit => kontext.Jetzt() - start;

        public bool IsDue => laeuft && Laufzeit >= dauer;

        public void StartRound(int round)
        {
            folge = Enumerable.Range(0, FarbfolgeEvaluator.MaxLaenge)
                .Select(_ => Math.Clamp(kontext.Zufall(0, FarbfolgeEvaluator.Farben), 0, FarbfolgeEvaluator.Farben - 1))
                .ToArray();
            start = kontext.Jetzt() + vorlauf;
            laufend = new();
            gezaehlt = new();
            laeuft = true;
        }

        public object? Accept(Player player, JsonElement payload)
        {
            if (MinigamePayload.Read<ColorSequencePayload>(payload) is not { Colors: { } farben } abgabe)
                return null;

            var zeit = Laufzeit;

            // Im Vorlauf steht noch keine Folge; ab der Frist zaehlt nichts mehr, auch vor dem Schliessen.
            if (!laeuft || zeit < TimeSpan.Zero || zeit >= dauer)
                return null;

            var merker = laufend.GetValueOrDefault(player.Id) ?? new Merker();

            // Eine alte oder unvollstaendige Folge zaehlt nicht, auch nicht als Fehler.
            if (abgabe.Length != merker.Laenge || farben.Count != merker.Laenge
                || zeit - merker.Seit < TimeSpan.FromMilliseconds(schrittMs * merker.Laenge))
                return null;

            merker.Nimm(farben.SequenceEqual(folge.Take(merker.Laenge)), zeit);
            laufend[player.Id] = merker;
            return merker.Stand;
        }

        /// <summary>Abgegeben hat, wer einen Fehler gemacht hat - dann ist er fuer diese Runde gesperrt.</summary>
        public bool HasSubmitted(Guid playerId) => laufend.TryGetValue(playerId, out var merker) && merker.Stand.Fertig;

        public void CloseRound()
        {
            gezaehlt = laufend.ToDictionary(m => m.Key, m => m.Value.Stand);
            laeuft = false;
        }

        /// <summary>Verwirft nur eine laufende Runde - danach bleibt das Ergebnis stehen.</summary>
        public void DiscardRunning()
        {
            if (!laeuft)
                return;

            laufend = new();
            laeuft = false;
        }

        public void Clear()
        {
            folge = [];
            laufend = new();
            gezaehlt = new();
            laeuft = false;
        }

        public object? InfoFor(Player? player, MinigamePhase phase)
        {
            var info = new ColorSequenceClientInfo { DurationSeconds = (int)dauer.TotalSeconds, StepMs = schrittMs };

            if (phase == MinigamePhase.Running && laeuft)
                info.RemainingMs = (int)Math.Clamp((dauer - Laufzeit).TotalMilliseconds, 0, dauer.TotalMilliseconds);

            if (player == null)
                return info;

            var merker = laufend.GetValueOrDefault(player.Id);
            info.OwnLength = merker?.Stand.Laenge ?? 0;

            if (phase == MinigamePhase.Running && laeuft && !kontext.ImCountdown && merker?.Stand.Fertig != true)
            {
                info.Length = merker?.Laenge ?? FarbfolgeEvaluator.StartLaenge;
                info.Sequence = folge.Take(info.Length).ToList();
            }

            if (phase == MinigamePhase.Finished)
            {
                var gewinner = FarbfolgeEvaluator.Gewinner(gezaehlt);
                info.IsWinner = gewinner.Contains(player.Id);
                info.WinnerNames = gewinner.Select(id => kontext.NameVon(id) ?? "?").OrderBy(n => n).ToList();
                info.WinnerLength = gewinner.Count > 0 ? gezaehlt[gewinner.First()].Laenge : 0;
            }

            return info;
        }

        /// <summary>Wie weit ein Telefon in der laufenden Runde ist.</summary>
        private sealed class Merker
        {
            /// <summary>So lang ist die Folge, die gerade dran ist.</summary>
            public int Laenge { get; private set; } = FarbfolgeEvaluator.StartLaenge;

            /// <summary>Seit wann sie dran ist, in der Laufzeit der Runde.</summary>
            public TimeSpan Seit { get; private set; }

            public FarbfolgeStand Stand { get; private set; } = new(0, false);

            public void Nimm(bool richtig, TimeSpan zeit)
            {
                Stand = richtig ? new(Laenge, Laenge >= FarbfolgeEvaluator.MaxLaenge) : Stand with { Fertig = true };

                if (Stand.Fertig)
                    return;

                Laenge++;
                Seit = zeit;
            }
        }
    }
}
