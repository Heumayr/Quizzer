using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using System.Text.Json;

namespace LocalBuzzer.Service.Base.States.Minispiele
{
    /// <summary>
    /// Was das Telefon beim Montagsmaler schickt - genau eines davon: ein Rateversuch, ein Stueck Strich, zurueck, leeren oder die
    /// Bitte um das Bild. Feldnamen = <c>maler.js</c>.
    /// </summary>
    public sealed class DrawingPayload
    {
        public string? Guess { get; set; }

        /// <summary>Die laufende Nummer des Strichs; dieselbe wie zuletzt setzt ihn fort.</summary>
        public int? Stroke { get; set; }

        public int Color { get; set; }

        public int Width { get; set; }

        /// <summary>x, y, x, y … auf der Flaeche <see cref="MalerBild.Breite"/> mal <see cref="MalerBild.Hoehe"/>.</summary>
        public List<int>? Points { get; set; }

        public bool Undo { get; set; }

        public bool Clear { get; set; }

        /// <summary>Nach dem Wiederverbinden: der Maler holt sein Bild zurueck.</summary>
        public bool Load { get; set; }
    }

    /// <summary>Ein Strich fuer das neu verbundene Telefon des Malers.</summary>
    public sealed class DrawingStrokeInfo
    {
        public int Number { get; set; }

        public int Color { get; set; }

        public int Width { get; set; }

        public IReadOnlyList<int> Points { get; set; } = [];
    }

    /// <summary>Was ein Telefon beim Montagsmaler sieht - das Bild nur der Maler; die anderen schauen auf den Beamer.</summary>
    public sealed class DrawingClientInfo
    {
        /// <summary>Begriff, Raten und Aufloesung wie beim Erklaerbaer.</summary>
        public ExplainItClientInfo Round { get; set; } = new();

        /// <summary>So viele Striche hat das Bild am Server - fehlen sie am Telefon des Malers, holt es sie mit <c>load</c>.</summary>
        public int StrokeCount { get; set; }

        /// <summary>Nur als Antwort auf <c>load</c> und nur fuer den Maler; sonst leer.</summary>
        public List<DrawingStrokeInfo> Strokes { get; set; } = new();
    }

    /// <summary>
    /// Der Montagsmaler am Server (M53): Begriff, Maler und Raten sind die Regeln des Erklaerbaers (<see cref="ExplainItRules"/>),
    /// dazu kommt das Bild. Malen darf nur der Maler, nach dem Countdown und vor der Frist; jeder Zug wird geprueft
    /// (<see cref="MalerBild"/>) und geht an den Beamer - an kein anderes Telefon.
    /// </summary>
    public sealed class DrawingRules : IMinigamePairRules, IMinigameHiddenStartRules
    {
        /// <summary>Das Telefon buendelt auf hoechstens zehn Zuege je Sekunde; das Dreifache laesst dem WLAN Luft.</summary>
        private const int MaxZuegeJeSekunde = 30;

        private readonly MinigameRulesContext kontext;
        private readonly ExplainItRules raten;
        private MalerBild bild = new();
        private SlidingRateLimit takt = NeuerTakt();
        private bool laeuft;
        private bool mitBild;

        public DrawingRules(MinigameSetup setup, MinigameRulesContext kontext)
        {
            ArgumentNullException.ThrowIfNull(setup);
            this.kontext = kontext;
            raten = new(setup, kontext);
        }

        public MinigameKind Kind => MinigameKind.Drawing;

        public Guid? ChooserId => raten.ChooserId;

        public Guid? PartnerId => null;

        /// <summary>Fuer den Spielleiter: der Begriff der laufenden oder letzten Runde - nie fuer ein Telefon.</summary>
        public string? CurrentTerm => raten.CurrentTerm;

        /// <summary>Fuer den Beamer: das Bild der laufenden oder letzten Runde.</summary>
        public IReadOnlyList<MalerStrich> Striche => bild.Striche;

        public IReadOnlyDictionary<Guid, object> CurrentSubmissions => raten.CurrentSubmissions;

        public bool IsDue => raten.IsDue;

        public void StartRound(int round)
        {
            raten.StartRound(round);
            NeuesBild();
            laeuft = true;
        }

        public object? Accept(Player player, JsonElement payload)
        {
            ArgumentNullException.ThrowIfNull(player);

            if (player.Id != raten.ChooserId)
                return raten.Accept(player, payload);

            if (!laeuft || kontext.ImCountdown || raten.IsDue || MinigamePayload.Read<DrawingPayload>(payload) is not { } abgabe
                || !takt.TryTake(kontext.Jetzt()))
                return null;

            if (abgabe.Load)
            {
                mitBild = true;
                return new MalerNachgeladen();
            }

            if (Zug(abgabe) is not { } zug || !bild.Wende(zug))
                return null;

            mitBild = false;
            return zug;
        }

        /// <summary>Ist der Begriff erraten, hat jeder abgegeben - auch der Maler.</summary>
        public bool HasSubmitted(Guid playerId) => raten.HasSubmitted(playerId);

        public void CloseRound()
        {
            raten.CloseRound();
            laeuft = false;
        }

        public void DiscardRunning()
        {
            raten.DiscardRunning();
            laeuft = false;
        }

        public void Clear()
        {
            raten.Clear();
            NeuesBild();
            laeuft = false;
        }

        /// <summary>Der Spielleiter legt den Maler fest (E1); mitten in der Runde kommt ein neuer Begriff, also auch ein leeres Bild.</summary>
        public bool SetPair(Guid chooserId, Guid? partnerId)
        {
            var bisher = raten.ChooserId;

            if (!raten.SetPair(chooserId, partnerId))
                return false;

            if (bisher != chooserId)
                NeuesBild();

            return true;
        }

        public object? InfoFor(Player? player, MinigamePhase phase)
        {
            var info = new DrawingClientInfo { Round = (ExplainItClientInfo)raten.InfoFor(player, phase)! };

            if (player == null || player.Id != raten.ChooserId || !laeuft)
                return info;

            info.StrokeCount = bild.Anzahl;

            if (mitBild)
                info.Strokes = bild.Striche
                    .Select(s => new DrawingStrokeInfo { Number = s.Nummer, Color = s.Farbe, Width = s.Staerke, Points = s.Punkte })
                    .ToList();

            return info;
        }

        private static MalerZug? Zug(DrawingPayload abgabe)
            => abgabe.Clear ? new(MalerSchritt.Leeren)
                : abgabe.Undo ? new(MalerSchritt.Zurueck)
                : abgabe is { Stroke: { } nummer, Points: { } punkte } ? new(MalerSchritt.Strich, new(nummer, abgabe.Color, abgabe.Width, punkte))
                : null;

        private void NeuesBild()
        {
            bild = new();
            takt = NeuerTakt();
            mitBild = false;
        }

        private static SlidingRateLimit NeuerTakt() => new(MaxZuegeJeSekunde, TimeSpan.FromSeconds(1));
    }

    /// <summary>Der Maler hat sein Bild nachgeladen - fuer den Beamer aendert sich nichts.</summary>
    public sealed record MalerNachgeladen;
}
