using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using System.Text.Json;

namespace LocalBuzzer.Service.Base.States.Minispiele
{
    /// <summary>Was das Telefon beim Hochstapler abgibt: in Phase 1 „bereit“, in Phase 2 den Verdacht. Feldnamen = <c>hochstapler.js</c>.</summary>
    public sealed class ImpostorPayload
    {
        public bool Ready { get; set; }

        /// <summary>Wen dieses Telefon fuer den Hochstapler haelt.</summary>
        public Guid? Suspect { get; set; }
    }

    /// <summary>
    /// Was ein Telefon beim Hochstapler sieht. <b>Den Begriff nie der Hochstapler, und wer es ist, vor dem Ende nur er selbst</b> -
    /// fuer alle anderen steht im Zustand nichts, woran man es ablesen koennte.
    /// </summary>
    public sealed class ImpostorClientInfo
    {
        public int DurationSeconds { get; set; }

        /// <summary>So viel Zeit bleibt an der Serveruhr, gemessen beim Versand; <c>null</c> ausserhalb der Runde.</summary>
        public int? RemainingMs { get; set; }

        /// <summary>1 = reden, 2 = abstimmen; 0 vor der ersten Phase.</summary>
        public int Stage { get; set; }

        /// <summary>Dieses Telefon ist der Hochstapler - erst nach dem Countdown.</summary>
        public bool IsImpostor { get; set; }

        /// <summary>Der Begriff - fuer alle ausser dem Hochstapler, erst nach dem Countdown.</summary>
        public string? Term { get; set; }

        /// <summary>In Phase 2: wer zur Wahl steht - alle ausser einem selbst.</summary>
        public List<MinigamePlayerOption> Candidates { get; set; } = new();

        /// <summary>Wen dieses Telefon gewaehlt hat.</summary>
        public string? OwnSuspect { get; set; }

        /// <summary>Erst nach der Wahl: wer es war.</summary>
        public string? ImpostorName { get; set; }

        /// <summary>Erst nach der Wahl: der Begriff, auch fuer den Hochstapler.</summary>
        public string? Solution { get; set; }

        /// <summary>Erst nach der Wahl: ob er allein die meisten Stimmen hatte.</summary>
        public bool Caught { get; set; }

        /// <summary>Erst nach der Wahl: erkannt - oder als Hochstapler davongekommen.</summary>
        public bool IsWinner { get; set; }
    }

    /// <summary>
    /// Der Hochstapler am Server (M53), zwei Phasen als zwei Runden des Rahmens. Phase 1: ein Begriff aus den Zeilen, ein
    /// ausgeloster Mitspieler bekommt ihn nicht; „bereit“ von allen schliesst sie. Phase 2: jeder waehlt einen anderen Mitspieler.
    /// Eine Wiederholung der Phase 1 zieht Begriff und Hochstapler neu, weil beides schon beredet ist.
    /// </summary>
    public sealed class ImpostorRules : IMinigameHiddenStartRules
    {
        private readonly MinigameRulesContext kontext;
        private readonly TimeSpan vorlauf;
        private readonly TimeSpan dauer;
        private readonly IReadOnlyList<string> begriffe;
        private int gezogen;
        private int phase;
        private bool laeuft;
        private bool aufgeloest;
        private TimeSpan start;
        private string? begriff;
        private Guid? hochstapler;
        private HashSet<Guid> bereit = new();
        private Dictionary<Guid, Guid> stimmen = new();

        public ImpostorRules(MinigameSetup setup, MinigameRulesContext kontext)
        {
            ArgumentNullException.ThrowIfNull(setup);
            this.kontext = kontext;
            vorlauf = TimeSpan.FromSeconds(Math.Max(0, setup.CountdownSeconds));
            dauer = TimeSpan.FromSeconds(Math.Max(1, setup.DurationSeconds));
            begriffe = (setup.Content ?? []).Select(z => z.Text).Where(t => t.Any(char.IsLetterOrDigit)).ToList();
        }

        public MinigameKind Kind => MinigameKind.Impostor;

        public IReadOnlyDictionary<Guid, object> CurrentSubmissions
            => (phase == 1 ? bereit.ToList() : stimmen.Keys.ToList()).ToDictionary(id => id, _ => (object)new PhasenAbgabe(phase));

        private TimeSpan Laufzeit => kontext.Jetzt() - start;

        public bool IsDue => laeuft && Laufzeit >= dauer;

        /// <summary>Erst nach der Wahl: wer es war und wer wen verdaechtigt hat.</summary>
        public HochstaplerRunde? Auswertung
            => aufgeloest && hochstapler is { } h ? new(h, begriff ?? "?", new Dictionary<Guid, Guid>(stimmen)) : null;

        /// <summary>Ab dem Start, nur fuer das Fenster des Spielleiters (F-M53-1) - nie in <see cref="InfoFor"/>.</summary>
        public (Guid Hochstapler, string Begriff)? Geheimnis => hochstapler is { } h ? (h, begriff ?? "?") : null;

        public void StartRound(int round)
        {
            phase = round >= 2 ? 2 : 1;

            if (phase == 1)
            {
                begriff = begriffe.Count > 0 ? begriffe[gezogen++ % begriffe.Count] : null;
                hochstapler = Lose();
                bereit = new();
            }

            stimmen = new();
            aufgeloest = false;
            start = kontext.Jetzt() + vorlauf;
            laeuft = true;
        }

        public object? Accept(Player player, JsonElement payload)
        {
            if (MinigamePayload.Read<ImpostorPayload>(payload) is not { } abgabe)
                return null;

            var zeit = Laufzeit;
            if (!laeuft || zeit < TimeSpan.Zero || zeit >= dauer)
                return null;

            // Phase 1 nimmt nur „bereit“, Phase 2 nur einen Verdacht - das andere ist alt oder gefaelscht.
            if (phase == 1)
                return abgabe is { Ready: true, Suspect: null } && bereit.Add(player.Id) ? new PhasenAbgabe(1) : null;

            if (abgabe.Ready || abgabe.Suspect is not { } verdacht || verdacht == player.Id || !IstMitspieler(verdacht))
                return null;

            return stimmen.TryAdd(player.Id, verdacht) ? new PhasenAbgabe(2) : null;
        }

        public bool HasSubmitted(Guid playerId) => phase == 1 ? bereit.Contains(playerId) : phase == 2 && stimmen.ContainsKey(playerId);

        public void CloseRound()
        {
            laeuft = false;
            aufgeloest = phase == 2;
        }

        /// <summary>Ein Abbruch verwirft nur eine laufende Phase - nach der Wahl bleibt die Aufloesung stehen.</summary>
        public void DiscardRunning()
        {
            if (!laeuft)
                return;

            laeuft = false;
            aufgeloest = false;
        }

        /// <summary>Welche Begriffe dran waren, bleibt gemerkt - sonst kaeme nach dem Zuruecksetzen derselbe noch einmal.</summary>
        public void Clear()
        {
            phase = 0;
            laeuft = false;
            aufgeloest = false;
            begriff = null;
            hochstapler = null;
            bereit = new();
            stimmen = new();
        }

        public object? InfoFor(Player? player, MinigamePhase rahmen)
        {
            var info = new ImpostorClientInfo { DurationSeconds = (int)dauer.TotalSeconds, Stage = phase };

            if (rahmen == MinigamePhase.Running && laeuft)
                info.RemainingMs = (int)Math.Clamp((dauer - Laufzeit).TotalMilliseconds, 0, dauer.TotalMilliseconds);

            var runde = Auswertung;
            if (runde != null)
            {
                info.ImpostorName = kontext.NameVon(runde.Hochstapler) ?? "?";
                info.Solution = runde.Begriff;
                info.Caught = runde.Entlarvt;
            }

            if (player == null)
                return info;

            // Zwischen den Phasen steht der Begriff weiter da; nach einem Abbruch nicht mehr.
            if (phase > 0 && !kontext.ImCountdown && (rahmen != MinigamePhase.Finished || aufgeloest))
            {
                info.IsImpostor = player.Id == hochstapler;
                info.Term = info.IsImpostor ? null : begriff;
            }

            if (phase == 2)
                info.Candidates = Kandidaten(kontext, player.Id);

            info.OwnSuspect = stimmen.TryGetValue(player.Id, out var verdacht) ? kontext.NameVon(verdacht) ?? "?" : null;
            info.IsWinner = runde != null
                && (player.Id == runde.Hochstapler ? runde.Stimmen.Count > 0 && !runde.Entlarvt : runde.Erkannt(player.Id));

            return info;
        }

        /// <summary>Alle Mitspieler ausser einem selbst, nach Namen - auch „Wer von uns?“ waehlt so.</summary>
        internal static List<MinigamePlayerOption> Kandidaten(MinigameRulesContext kontext, Guid ohne)
            => kontext.Mitspieler()
                .Where(p => p.Id != ohne)
                .Select(p => new MinigamePlayerOption { Id = p.Id, Name = kontext.NameVon(p.Id) ?? "?" })
                .OrderBy(p => p.Name, StringComparer.CurrentCulture)
                .ToList();

        /// <summary>Gelost wird unter den verbundenen Telefonen - ein getrennter Hochstapler wuesste nichts von seiner Rolle.</summary>
        private Guid? Lose()
        {
            var alle = kontext.Mitspieler();
            var verbunden = alle.Where(p => p.ConnectionState == PlayerConnection.Connected).ToList();
            var topf = verbunden.Count > 0 ? verbunden : alle;

            return topf.Count > 0 ? topf[Math.Clamp(kontext.Zufall(0, topf.Count), 0, topf.Count - 1)].Id : null;
        }

        private bool IstMitspieler(Guid id) => kontext.Mitspieler().Any(p => p.Id == id);
    }
}
