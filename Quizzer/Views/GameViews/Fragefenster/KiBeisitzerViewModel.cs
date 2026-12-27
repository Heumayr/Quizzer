using Quizzer.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Server;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>
    /// Der KI-Beisitzer während einer Frage (M81): ob eine Antwort gilt, ein Hinweis mehr, etwas Wissenswertes zur Auflösung.
    /// Er kennt die Lösung und gehört deshalb nur dem Spielleiter. Gewertet und gezeigt wird nichts von selbst.
    /// </summary>
    public sealed class KiBeisitzerViewModel(IBeisitzerFenster fenster) : ViewModelBase
    {
        private readonly List<string> gesagt = [];

        /// <summary>Der Weg zur KI. Tests setzen eine eigene Quelle ein.</summary>
        internal Func<KiHilfeAnfrage, CancellationToken, Task<KiHilfeAntwort>> FrageKi { get; set; } = KiZugang.HilfeAsync;

        public KiLauf Lauf { get; } = new();

        protected override Task OnloadAsync()
        {
            OnPropertyChanged(string.Empty);
            return Task.CompletedTask;
        }

        public override Task VMSaveAsync() => Task.CompletedTask;

        /// <summary>Zugemacht mitten in der Anfrage: sie soll nicht weiterzählen.</summary>
        protected override Task OnClosed()
        {
            Lauf.Beende();
            return base.OnClosed();
        }

        // ---- Antworten ----

        /// <summary>Eine Antwort, die jemand gerade gesagt hat.</summary>
        public string Antwort { get => field; set { field = value ?? string.Empty; OnPropertyChanged(); } } = string.Empty;

        public ObservableCollection<KiAntwortzeile> Zeilen { get; } = [];

        /// <summary>Nur beim Freitext kommen Antworten in Worten vom Telefon; eine Schätzung rechnet das Programm selbst.</summary>
        public Visibility AbgabenVisibility => fenster.Question is FreeTextQuestion ? Visibility.Visible : Visibility.Collapsed;

        public Visibility WertenVisibility => Zeilen.Any(z => z.Karte != null) ? Visibility.Visible : Visibility.Collapsed;

        public ICommand AntwortCommand => field ??= new AsyncRelayCommand(_ => WerteAntwortAsync(), _ => !Lauf.Arbeitet && !string.IsNullOrWhiteSpace(Antwort));

        internal Task WerteAntwortAsync() => WerteAsync(() => [new KiAntwortzeile(string.Empty, Gekappt(Antwort), null)]);

        public ICommand AbgabenCommand => field ??= new AsyncRelayCommand(_ => WerteAbgabenAsync(), _ => !Lauf.Arbeitet && Offene().Count > 0);

        internal Task WerteAbgabenAsync() => WerteAsync(Offene);

        /// <summary>Was das Programm schon als richtig erkannt hat, braucht keine zweite Meinung.</summary>
        private List<KiAntwortzeile> Offene()
            => [.. fenster.Karten
                .Where(k => k.Suggestion != ScoreSuggestion.Right && !string.IsNullOrWhiteSpace(k.InputResult?.Value))
                .Select(k => new KiAntwortzeile(k.Player.CalculatedDisplayName, Gekappt(k.InputResult!.Value), k))];

        private Task WerteAsync(Func<List<KiAntwortzeile>> antworten) => Lauf.LaufeAsync("Die KI vergleicht mit der Lösung …", async ct =>
        {
            var zeilen = antworten();

            if (zeilen.Count == 0 || Anfrage(KiHilfeArt.AntwortWerten) is not { } anfrage)
                return;

            Zeilen.Clear();
            zeilen.ForEach(Zeilen.Add);
            OnPropertyChanged(nameof(WertenVisibility));

            // Nummern statt Namen: wer es war, geht die KI nichts an.
            anfrage.Antworten = [.. zeilen.Select((z, i) => new KiSpielerantwort($"A{i + 1}", z.Antwort))];
            var antwort = await FrageKi(anfrage, ct);

            for (var i = 0; i < zeilen.Count; i++)
                zeilen[i].Setze(antwort.Urteile.FirstOrDefault(u => u.Kennung == $"A{i + 1}")
                    ?? new KiUrteil { Grund = "Dazu hat die KI nichts gesagt." });

            Lauf.Status = $"Vorschlag der KI{KiZugang.Rest(antwort.VerbleibendHeute)}. Du entscheidest.";
        });

        public ICommand WertenCommand => field ??= new RelayCommand(_ => Werte(), _ => !Lauf.Arbeitet && !fenster.IstGebucht && Zeilen.Any(z => z is { Karte: not null, Gewaehlt: true }));

        /// <summary>Ein Vorschlag wie der des Programms: im Bewertungsfenster steht „richtig" und lässt sich ändern.</summary>
        internal void Werte()
        {
            var richtig = Zeilen.Where(z => z is { Karte: not null, Gewaehlt: true }).ToList();

            foreach (var zeile in richtig)
                zeile.Karte!.Suggestion = ScoreSuggestion.Right;

            Zeilen.Clear();
            OnPropertyChanged(nameof(WertenVisibility));
            Lauf.Status = $"{(richtig.Count == 1 ? "Eine Antwort steht" : $"{richtig.Count} Antworten stehen")} im Bewertungsfenster auf „richtig“. Gebucht wird dort.";
        }

        // ---- Zum Vorlesen ----

        public string Titel { get => field; private set { field = value; OnPropertyChanged(); } } = string.Empty;

        public string Text { get => field; private set { field = value; OnPropertyChanged(); OnPropertyChanged(nameof(TextVisibility)); } } = string.Empty;

        public Visibility TextVisibility => Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public ICommand HinweisCommand => field ??= new AsyncRelayCommand(_ => GibHinweisAsync(), _ => !Lauf.Arbeitet);

        internal Task GibHinweisAsync() => SchreibeAsync(KiHilfeArt.Zusatzhinweis, "Die KI sucht einen Hinweis, der nichts verrät …", "Hinweis zum Vorlesen", gesagt.Add);

        public ICommand WissenswertesCommand => field ??= new AsyncRelayCommand(_ => ErzaehleAsync(), _ => !Lauf.Arbeitet);

        internal Task ErzaehleAsync() => SchreibeAsync(KiHilfeArt.Wissenswertes, "Die KI überlegt, was es dazu zu erzählen gibt …", "Nach der Auflösung - verrät die Lösung", _ => { });

        private Task SchreibeAsync(KiHilfeArt art, string beginn, string titel, Action<string> merke) => Lauf.LaufeAsync(beginn, async ct =>
        {
            if (Anfrage(art) is not { } anfrage)
                return;

            var antwort = await FrageKi(anfrage, ct);

            if (antwort.Text.Length == 0)
            {
                Lauf.Status = "Der KI ist nichts eingefallen. Noch einmal versuchen hilft manchmal.";
                return;
            }

            merke(antwort.Text);
            (Titel, Text) = (titel, antwort.Text);
            Lauf.Status = $"Fertig{KiZugang.Rest(antwort.VerbleibendHeute)}.";
        });

        private KiHilfeAnfrage? Anfrage(KiHilfeArt art)
        {
            if (fenster.Question is not { } frage || !KiFragenleser.Kennt(frage.Typ))
            {
                Lauf.Status = "Zu diesem Fragetyp kann die KI nichts sagen.";
                return null;
            }

            return new KiHilfeAnfrage
            {
                Art = art,
                Fragen = [KiFragenleser.Lies(frage)],
                Stand = art == KiHilfeArt.Zusatzhinweis && gesagt.Count > 0 ? string.Join("\n", gesagt.Select(g => $"- {g}")) : string.Empty,
            };
        }

        private static string Gekappt(string text)
            => text.Trim() is { Length: > KiHilfeAnfrage.MaxAntwortZeichen } lang ? lang[..KiHilfeAnfrage.MaxAntwortZeichen] : text.Trim();
    }
}
