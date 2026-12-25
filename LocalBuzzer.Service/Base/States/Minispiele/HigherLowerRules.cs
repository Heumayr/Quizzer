using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using System.Text.Json;

namespace LocalBuzzer.Service.Base.States.Minispiele
{
    /// <summary>Was das Telefon bei „Höher oder tiefer“ abgibt. Feldname = <c>vergleich.js</c>.</summary>
    public sealed class HigherLowerPayload
    {
        /// <summary><c>true</c> = hoeher; fehlt sie, ist die Abgabe kaputt.</summary>
        public bool? Higher { get; set; }
    }

    /// <summary>Was ein Telefon bei „Höher oder tiefer“ sieht - den naechsten Wert erst nach der Runde.</summary>
    public sealed class HigherLowerClientInfo
    {
        public int DurationSeconds { get; set; }

        /// <summary>So viel Zeit bleibt an der Serveruhr, gemessen beim Versand; <c>null</c> ausserhalb der Runde.</summary>
        public int? RemainingMs { get; set; }

        /// <summary>Der offene Wert - erst nach dem Countdown.</summary>
        public string? CurrentName { get; set; }

        public string? CurrentValue { get; set; }

        /// <summary>Womit verglichen wird - erst nach dem Countdown und zuerst ohne Zahl.</summary>
        public string? NextName { get; set; }

        /// <summary>Erst nach der Runde.</summary>
        public string? NextValue { get; set; }

        /// <summary>Was dieses Telefon gewaehlt hat; <c>null</c>, solange nichts.</summary>
        public bool? OwnHigher { get; set; }

        /// <summary>Erst nach der Runde: ob die Wahl stimmte; <c>null</c>, wenn dieses Telefon nicht gewaehlt hat.</summary>
        public bool? OwnCorrect { get; set; }

        /// <summary>Ob dieses Telefon noch dabei ist.</summary>
        public bool StillIn { get; set; }

        /// <summary>Erst am Ende: ob dieser Spieler gewonnen hat.</summary>
        public bool IsWinner { get; set; }

        public List<string> WinnerNames { get; set; } = new();
    }

    /// <summary>
    /// „Höher oder tiefer“ am Server (M53): die Werte aus den Zeilen, einmal gemischt; je Runde der Vergleich mit dem naechsten.
    /// Wer falsch liegt oder nichts waehlt, spielt nicht mehr mit. Zu Ende ist es, wenn hoechstens einer uebrig ist oder die Werte
    /// ausgehen. Den naechsten Wert kennt bis zum Ende der Runde nur dieser Server.
    /// </summary>
    public sealed class HigherLowerRules : IMinigameHiddenStartRules
    {
        private readonly MinigameRulesContext kontext;
        private readonly TimeSpan vorlauf;
        private readonly TimeSpan dauer;
        private readonly int hoechstensRunden;
        private readonly IReadOnlyList<VergleichsWert> alle;
        private readonly List<IReadOnlyDictionary<Guid, bool>> runden = new();
        private List<VergleichsWert> folge = new();
        private Dictionary<Guid, bool> wahl = new();
        private int runde;
        private bool laeuft;
        private TimeSpan start;

        public HigherLowerRules(MinigameSetup setup, MinigameRulesContext kontext)
        {
            ArgumentNullException.ThrowIfNull(setup);
            this.kontext = kontext;
            vorlauf = TimeSpan.FromSeconds(Math.Max(0, setup.CountdownSeconds));
            dauer = TimeSpan.FromSeconds(Math.Max(1, setup.DurationSeconds));
            hoechstensRunden = setup.TotalRounds;
            alle = (setup.Content ?? []).Select(z => HoeherTieferWerte.Lies(z.Text)).OfType<VergleichsWert>().ToList();
        }

        public MinigameKind Kind => MinigameKind.HigherLower;

        /// <summary>Je gespielter Runde, wer gewaehlt hat und ob es stimmte - fuer die Wertung.</summary>
        public IReadOnlyList<IReadOnlyDictionary<Guid, bool>> Runden => runden.ToList();

        /// <summary>Der offene Wert der laufenden oder letzten Runde.</summary>
        public VergleichsWert? Bisher => runde >= 1 && runde < folge.Count ? folge[runde - 1] : null;

        /// <summary>Womit verglichen wird - <b>samt Zahl</b>, also vor dem Ende der Runde nur der Name fuer Beamer und Telefone.</summary>
        public VergleichsWert? Naechster => runde >= 1 && runde < folge.Count ? folge[runde] : null;

        public IReadOnlyDictionary<Guid, object> CurrentSubmissions => wahl.Keys.ToDictionary(id => id, _ => (object)new HoeherTieferAbgabe());

        private TimeSpan Laufzeit => kontext.Jetzt() - start;

        public bool IsDue => laeuft && Laufzeit >= dauer;

        public bool IsDecided
            => !laeuft && runden.Count > 0 && (runden.Count >= folge.Count - 1 || kontext.Mitspieler().Count(p => Dabei(p.Id)) <= 1);

        public void StartRound(int round)
        {
            runde = Math.Max(1, round);

            if (runde == 1)
                folge = Shuffle.Order(alle.Count, kontext.Zufall).Select(i => alle[i]).Take(hoechstensRunden + 1).ToList();

            // Eine Wiederholung nimmt die Runde zurueck - wer in ihr ausgeschieden ist, spielt wieder mit.
            if (runden.Count >= runde)
                runden.RemoveRange(runde - 1, runden.Count - runde + 1);

            wahl = new();
            start = kontext.Jetzt() + vorlauf;
            laeuft = true;
        }

        public object? Accept(Player player, JsonElement payload)
        {
            if (MinigamePayload.Read<HigherLowerPayload>(payload)?.Higher is not { } hoeher)
                return null;

            var zeit = Laufzeit;
            if (!laeuft || Naechster == null || zeit < TimeSpan.Zero || zeit >= dauer || !Dabei(player.Id))
                return null;

            return wahl.TryAdd(player.Id, hoeher) ? new HoeherTieferAbgabe() : null;
        }

        public bool Plays(Guid playerId) => Dabei(playerId);

        public string? WatcherText => "Du bist raus – schau zu, wer am weitesten kommt.";

        public bool HasSubmitted(Guid playerId) => wahl.ContainsKey(playerId);

        public void CloseRound()
        {
            if (laeuft && Bisher is { } bisher && Naechster is { } naechster)
                runden.Add(wahl.ToDictionary(w => w.Key, w => HoeherTieferEvaluator.Richtig(bisher, naechster, w.Value)));

            laeuft = false;
        }

        public void DiscardRunning()
        {
            if (!laeuft)
                return;

            wahl = new();
            laeuft = false;
        }

        public void Clear()
        {
            runden.Clear();
            folge = new();
            wahl = new();
            runde = 0;
            laeuft = false;
        }

        public object? InfoFor(Player? player, MinigamePhase phase)
        {
            var info = new HigherLowerClientInfo { DurationSeconds = (int)dauer.TotalSeconds };

            if (phase == MinigamePhase.Running && laeuft)
                info.RemainingMs = (int)Math.Clamp((dauer - Laufzeit).TotalMilliseconds, 0, dauer.TotalMilliseconds);

            // Gezaehlt ist die Runde erst, wenn sie zu ist - nach einem Abbruch bleibt der naechste Wert verdeckt.
            var gezaehlt = !laeuft && runde >= 1 && runden.Count >= runde;

            if (!kontext.ImCountdown && Bisher is { } bisher && Naechster is { } naechster)
            {
                info.CurrentName = bisher.Name;
                info.CurrentValue = bisher.Anzeige;
                info.NextName = naechster.Name;
                info.NextValue = gezaehlt ? naechster.Anzeige : null;
            }

            if (player == null)
                return info;

            info.OwnHigher = wahl.TryGetValue(player.Id, out var hoeher) ? hoeher : null;
            info.OwnCorrect = gezaehlt && runden[^1].TryGetValue(player.Id, out var richtig) ? richtig : null;
            info.StillIn = Dabei(player.Id);

            if (phase == MinigamePhase.Finished)
            {
                var gewinner = HoeherTieferEvaluator.Gewinner(
                    kontext.Mitspieler().ToDictionary(p => p.Id, p => HoeherTieferEvaluator.Geschafft(runden, p.Id)));
                info.IsWinner = gewinner.Contains(player.Id);
                info.WinnerNames = gewinner.Select(id => kontext.NameVon(id) ?? "?").OrderBy(n => n).ToList();
            }

            return info;
        }

        private bool Dabei(Guid spieler) => HoeherTieferEvaluator.Geschafft(runden, spieler) == runden.Count;
    }
}
