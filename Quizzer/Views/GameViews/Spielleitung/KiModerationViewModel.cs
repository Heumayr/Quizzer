using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Server;
using Quizzer.Views.QuestionTypes.Editorteile;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>
    /// Texte zum Vorlesen und eine Stechfrage, passend zum Stand des Spiels (M81). Das Fenster gehört dem Spielleiter, auf den
    /// Beamer kommt davon nichts.
    /// </summary>
    public sealed class KiModerationViewModel(Func<Game?> spiel) : ViewModelBase
    {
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

        public IReadOnlyList<KiWunsch> Anlaesse { get; } =
        [
            new("Begrüßung", "Begrüßung vor der ersten Frage. Nenne den Namen des Spiels und mach neugierig auf die Themen."),
            new("Zwischenstand", "Zwischenstand. Wer führt, wer ist dicht dran, was ist noch möglich."),
            new("Vor der letzten Frage", "Ansage vor der letzten Frage. Spannung aufbauen: wer kann noch gewinnen."),
            new("Siegerrede", "Siegerrede am Ende des Spiels. Würdige zuerst die übrigen Plätze, der Sieg kommt zum Schluss."),
        ];

        /// <summary>Für den ganzen Abend, bis jemand etwas anderes hineinschreibt.</summary>
        public string Ton { get => field; set { field = value ?? string.Empty; OnPropertyChanged(); } } = string.Empty;

        public string Titel { get => field; private set { field = value; OnPropertyChanged(); } } = string.Empty;

        public string Text { get => field; private set { field = value; OnPropertyChanged(); OnPropertyChanged(nameof(TextVisibility)); } } = string.Empty;

        public Visibility TextVisibility => Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Die Lösung der Stechfrage, getrennt vom Text - sonst liest sie jemand mit vor.</summary>
        public string Loesung { get => field; private set { field = value; OnPropertyChanged(); OnPropertyChanged(nameof(LoesungVisibility)); } } = string.Empty;

        public Visibility LoesungVisibility => Loesung.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public Visibility GleichstandVisibility => spiel() is { } s && s.QuestionResults.Any() && KiModerationsstand.Gleichstand(s) ? Visibility.Visible : Visibility.Collapsed;

        public ICommand AnlassCommand => field ??= new AsyncRelayCommand(p => SchreibeAsync((KiWunsch)p!), _ => !Lauf.Arbeitet);

        internal Task SchreibeAsync(KiWunsch anlass) => Lauf.LaufeAsync("Die KI schreibt - meist unter einer Minute …", async ct =>
        {
            if (spiel() is not { } laufend)
                return;

            var antwort = await FrageKi(new KiHilfeAnfrage { Art = KiHilfeArt.Moderation, Anweisung = Wunsch(anlass.Anweisung), Stand = Stand(laufend) }, ct);

            if (antwort.Text.Length == 0)
            {
                Lauf.Status = "Der KI ist nichts eingefallen. Noch einmal versuchen hilft meistens.";
                return;
            }

            (Titel, Text, Loesung) = (anlass.Name, antwort.Text, string.Empty);
            Lauf.Status = $"Fertig{KiZugang.Rest(antwort.VerbleibendHeute)}. Ein zweiter Klick schreibt ihn anders.";
        });

        public ICommand StechfrageCommand => field ??= new AsyncRelayCommand(_ => StelleStechfrageAsync(), _ => !Lauf.Arbeitet);

        internal Task StelleStechfrageAsync() => Lauf.LaufeAsync("Die KI sucht eine Schätzfrage …", async ct =>
        {
            if (spiel() is not { } laufend)
                return;

            var antwort = await FrageKi(new KiHilfeAnfrage { Art = KiHilfeArt.Stechfrage, Anweisung = Ton.Trim(), Stand = Stand(laufend) }, ct);

            // Gebaut wie eine Frage im Katalog: dann ist die Lösung lesbar, und die Einheit gibt es wirklich.
            if (antwort.Entwurf is not { } entwurf
                || KiEntwurfUebersetzer.Baue(entwurf, Guid.Empty, _ => null, DateTime.Today).Frage is not { } frage
                || Eingabewertung.Loesung(frage) is not { Length: > 0 } loesung)
            {
                Lauf.Status = "Die KI hat keine brauchbare Frage geliefert. Bitte noch einmal versuchen.";
                return;
            }

            (Titel, Text) = ("Stechfrage: wer am nächsten liegt, gewinnt", entwurf.Fragetext.Trim());
            Loesung = $"Lösung, nur für dich: {loesung}" + (string.IsNullOrWhiteSpace(entwurf.Aufloesung) ? string.Empty : $"\n{entwurf.Aufloesung.Trim()}");
            Lauf.Status = $"Fertig{KiZugang.Rest(antwort.VerbleibendHeute)}. Auch die KI irrt sich - bei Zweifeln nachsehen.";
        });

        /// <summary>Was schon vorgelesen wurde, geht mit: der zweite Versuch soll anders klingen, und die nächste Stechfrage eine andere sein.</summary>
        private string Stand(Game laufend)
        {
            // Das Fenster bleibt oft den ganzen Abend offen, der Gleichstand nicht.
            OnPropertyChanged(nameof(GleichstandVisibility));
            var stand = KiModerationsstand.Beschreibe(laufend) + (Text.Length == 0 ? string.Empty : $"\nSchon vorgelesen, nicht wiederholen:\n{Text}");
            return stand.Length <= KiHilfeAnfrage.MaxStand ? stand : stand[..KiHilfeAnfrage.MaxStand];
        }

        private string Wunsch(string anlass) => string.IsNullOrWhiteSpace(Ton) ? anlass : $"{anlass} Ton und Anlass des Abends: {Ton.Trim()}";
    }
}
