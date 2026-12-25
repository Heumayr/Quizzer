using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using System.Text.Json;

namespace LocalBuzzer.Service.Base.States.Minispiele
{
    /// <summary>Was das Telefon bei „Wer von uns?“ abgibt: zuerst seine Angabe, dann je Runde einen Tipp. Feldnamen = <c>wervonuns.js</c>.</summary>
    public sealed class WhoAmongUsPayload
    {
        public string? Statement { get; set; }

        /// <summary>Von wem die Angabe sein soll.</summary>
        public Guid? Guess { get; set; }
    }

    /// <summary>Was ein Telefon bei „Wer von uns?“ sieht - vor dem Ende der Runde nie, von wem die Angabe ist; der Autor weiss es ohnehin.</summary>
    public sealed class WhoAmongUsClientInfo
    {
        public int DurationSeconds { get; set; }

        /// <summary>So viel Zeit bleibt an der Serveruhr, gemessen beim Versand; <c>null</c> ausserhalb der Runde.</summary>
        public int? RemainingMs { get; set; }

        /// <summary>1 = Angabe schreiben, 2 = raten; 0 vor der ersten Runde.</summary>
        public int Stage { get; set; }

        /// <summary>Die Angabe dieser Runde - erst nach dem Countdown.</summary>
        public string? Statement { get; set; }

        /// <summary>Sie ist von diesem Telefon - es tippt zur Tarnung mit.</summary>
        public bool IsOwn { get; set; }

        /// <summary>Wer zur Wahl steht - alle ausser einem selbst.</summary>
        public List<MinigamePlayerOption> Candidates { get; set; } = new();

        /// <summary>Wen dieses Telefon getippt hat.</summary>
        public string? OwnGuess { get; set; }

        /// <summary>Erst nach der Runde: von wem sie war.</summary>
        public string? AuthorName { get; set; }

        /// <summary>Erst nach der Runde: ob der Tipp stimmte.</summary>
        public bool OwnRight { get; set; }

        /// <summary>Erst nach der Runde: ob die eigene Angabe unerkannt blieb.</summary>
        public bool Unrecognized { get; set; }
    }

    /// <summary>
    /// „Wer von uns?“ am Server (M53). Runde 1 sammelt je Spieler eine Angabe, danach werden sie gemischt und je Runde eine geraten.
    /// <para>
    /// <b>Die Angaben sind persoenlich</b> und stehen nur hier im Speicher: der Text einer Runde ist mit dem Start der naechsten weg,
    /// ein Abbruch verwirft alle noch nicht gespielten, <see cref="Clear"/> (Frage zu) den Rest. In Meldungen, Wertung und
    /// Begruendung kommt nie ein Text - dort steht nur, wer richtig lag.
    /// </para>
    /// </summary>
    public sealed class WhoAmongUsRules : IMinigameHiddenStartRules
    {
        private readonly MinigameRulesContext kontext;
        private readonly TimeSpan vorlauf;
        private readonly TimeSpan dauer;
        private int runde;
        private bool laeuft;
        private bool aufgeloest;
        private TimeSpan start;
        private Dictionary<Guid, string> texte = new();
        private List<Guid> reihenfolge = new();
        private Dictionary<Guid, Guid> tipps = new();
        private SortedDictionary<int, WerVonUnsRunde> gespielt = new();

        public WhoAmongUsRules(MinigameSetup setup, MinigameRulesContext kontext)
        {
            ArgumentNullException.ThrowIfNull(setup);
            this.kontext = kontext;
            vorlauf = TimeSpan.FromSeconds(Math.Max(0, setup.CountdownSeconds));
            dauer = TimeSpan.FromSeconds(Math.Max(1, setup.DurationSeconds));
        }

        public MinigameKind Kind => MinigameKind.WhoAmongUs;

        /// <summary>So viele Angaben gibt es - daran haengt der Topf.</summary>
        public int Angaben => reihenfolge.Count;

        /// <summary>Die geratenen Angaben, ohne ihre Texte.</summary>
        public IReadOnlyList<WerVonUnsRunde> Gespielt => gespielt.Values.ToList();

        /// <summary>Fuer den Beamer: die Angabe der laufenden oder letzten Runde - sonst nirgends hin.</summary>
        public string? AktuelleAngabe => Autor is { } autor ? texte.GetValueOrDefault(autor) : null;

        /// <summary>Wie viele Angaben noch im Speicher stehen - die Probe auf das Loeschen.</summary>
        public int TexteImSpeicher => texte.Count;

        /// <summary>Von wem die Angabe der laufenden Runde ist; <c>null</c> beim Sammeln.</summary>
        private Guid? Autor => runde >= 2 && runde - 2 < reihenfolge.Count ? reihenfolge[runde - 2] : null;

        public IReadOnlyDictionary<Guid, object> CurrentSubmissions
            => (runde == 1 ? texte.Keys.ToList() : tipps.Keys.ToList()).ToDictionary(id => id, _ => (object)new PhasenAbgabe(runde));

        private TimeSpan Laufzeit => kontext.Jetzt() - start;

        public bool IsDue => laeuft && Laufzeit >= dauer;

        /// <summary>Zu Ende ist es, wenn jede Angabe geraten ist - auch gleich nach dem Sammeln, wenn niemand eine schrieb.</summary>
        public bool IsDecided => runde >= 1 && !laeuft && gespielt.Count >= reihenfolge.Count;

        public void StartRound(int round)
        {
            runde = Math.Max(1, round);

            if (runde == 1)
            {
                Vergiss();
            }
            else
            {
                // Was gespielt ist, wird nicht mehr gebraucht - auch nicht fuer eine Wiederholung, die nur die letzte Runde kennt.
                foreach (var frueher in reihenfolge.Take(runde - 2))
                    texte.Remove(frueher);

                gespielt.Remove(runde);
            }

            tipps = new();
            aufgeloest = false;
            start = kontext.Jetzt() + vorlauf;
            laeuft = true;
        }

        public object? Accept(Player player, JsonElement payload)
        {
            if (MinigamePayload.Read<WhoAmongUsPayload>(payload) is not { } abgabe)
                return null;

            var zeit = Laufzeit;
            if (!laeuft || zeit < TimeSpan.Zero || zeit >= dauer)
                return null;

            // Runde 1 nimmt nur Angaben, danach nur Tipps - das andere ist alt oder gefaelscht.
            if (runde == 1)
                return abgabe.Guess == null && Bereinige(abgabe.Statement) is { } text && texte.TryAdd(player.Id, text) ? new PhasenAbgabe(1) : null;

            if (abgabe.Statement != null || Autor == null || abgabe.Guess is not { } tipp || tipp == player.Id || !IstMitspieler(tipp))
                return null;

            return tipps.TryAdd(player.Id, tipp) ? new PhasenAbgabe(runde) : null;
        }

        public bool HasSubmitted(Guid playerId) => runde == 1 ? texte.ContainsKey(playerId) : tipps.ContainsKey(playerId);

        public void CloseRound()
        {
            laeuft = false;

            if (runde == 1)
            {
                // Nach Id geordnet und dann gemischt: die Reihenfolge haengt nur vom Zufall ab, nie davon, wer zuerst fertig war.
                var autoren = texte.Keys.Order().ToList();
                reihenfolge = Shuffle.Order(autoren.Count, kontext.Zufall).Select(i => autoren[i]).ToList();
            }
            else if (Autor is { } autor)
            {
                aufgeloest = true;
                gespielt[runde] = new(autor, new Dictionary<Guid, Guid>(tipps));
            }
        }

        /// <summary>
        /// Abbruch: die laufende Runde zaehlt nicht. Weg sind alle Texte ausser dem einer aufgeloesten Runde - auch zwischen zwei
        /// Runden, weil niemand die uebrigen mehr spielt.
        /// </summary>
        public void DiscardRunning()
        {
            laeuft = false;

            foreach (var autor in texte.Keys.Where(id => !aufgeloest || id != Autor).ToList())
                texte.Remove(autor);
        }

        public void Clear()
        {
            runde = 0;
            laeuft = false;
            aufgeloest = false;
            tipps = new();
            Vergiss();
        }

        public object? InfoFor(Player? player, MinigamePhase phase)
        {
            var info = new WhoAmongUsClientInfo { DurationSeconds = (int)dauer.TotalSeconds, Stage = Math.Min(runde, 2) };

            if (phase == MinigamePhase.Running && laeuft)
                info.RemainingMs = (int)Math.Clamp((dauer - Laufzeit).TotalMilliseconds, 0, dauer.TotalMilliseconds);

            if (Autor is not { } autor)
                return info;

            if (!kontext.ImCountdown)
                info.Statement = AktuelleAngabe;

            if (aufgeloest)
                info.AuthorName = kontext.NameVon(autor) ?? "?";

            if (player == null)
                return info;

            info.IsOwn = player.Id == autor && !kontext.ImCountdown;
            info.Candidates = ImpostorRules.Kandidaten(kontext, player.Id);
            info.OwnGuess = tipps.TryGetValue(player.Id, out var tipp) ? kontext.NameVon(tipp) ?? "?" : null;

            if (aufgeloest && gespielt.TryGetValue(runde, out var ergebnis))
            {
                info.OwnRight = ergebnis.Erkannt(player.Id);
                info.Unrecognized = player.Id == autor && ergebnis.Unerkannt;
            }

            return info;
        }

        /// <summary>Eine Zeile ohne Steuerzeichen, hoechstens <see cref="WerVonUnsEvaluator.MaxZeichen"/> lang; <c>null</c> ohne lesbaren Inhalt.</summary>
        private static string? Bereinige(string? text)
        {
            var sauber = string.Join(' ', new string((text ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c).ToArray())
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));

            return !sauber.Any(char.IsLetterOrDigit) ? null
                : sauber.Length > WerVonUnsEvaluator.MaxZeichen ? sauber[..WerVonUnsEvaluator.MaxZeichen] : sauber;
        }

        private void Vergiss()
        {
            texte = new();
            reihenfolge = new();
            gespielt = new();
        }

        private bool IstMitspieler(Guid id) => kontext.Mitspieler().Any(p => p.Id == id);
    }
}
