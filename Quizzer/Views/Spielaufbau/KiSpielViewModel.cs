using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Ki;
using Quizzer.Logic.Spielaufbau;
using Quizzer.Server;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// „Spiel mit KI bauen" (M80): Themen und Reihenzahl vorgeben, die KI schreibt alle Fragen samt Bildern und Quellen, man sieht sie
    /// durch und legt das Spiel an. Bis dahin steht nichts in der Datenbank.
    /// </summary>
    public sealed class KiSpielViewModel : ViewModelBase, IHasUnsavedChanges
    {
        private readonly KiSpielbrett brett = new();

        public KiSpielViewModel()
        {
            Bau = new KiFragenbau { Auftrag = () => Eingaben.Auftrag, Zellen = () => brett.Zellen, Problem = () => Problem };
            Bau.Geaendert += MeldeStand;
            Eingaben.Geaendert += Passe;
        }

        internal Func<KiHilfeAnfrage, CancellationToken, Task<KiHilfeAntwort>> FrageHilfe { get; set; } = KiZugang.HilfeAsync;

        public KiSpielEingaben Eingaben { get; } = new();

        public KiFragenbau Bau { get; }

        /// <summary>Das angelegte Spiel; <c>null</c> nach „Abbrechen".</summary>
        public Game? Angelegt { get; private set; }

        private string? Problem => KiSpielplan.Problem(Eingaben.Auftrag);

        public Visibility LeerVisibility => Bau.Spalten.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public string BauText => Bau.Fertig == 0 ? "Spiel bauen" : "Fehlende füllen";

        /// <summary>Was der Knopf kostet - oder was noch fehlt.</summary>
        public string Aufwand
            => Problem
                ?? (brett.Aufrufe == 0 ? "Alle Fragen sind da. Durchsehen, dann „Spiel anlegen“." : Bau.Kosten(Bau.Gesamt - Bau.Fertig, brett.Aufrufe));

        public bool HasUnsavedChanges => Angelegt == null && Bau.Fertig > 0;

        public string DiscardQuestion => $"{(Bau.Fertig == 1 ? "Eine Frage ist" : $"{Bau.Fertig} Fragen sind")} fertig, das Spiel ist noch nicht angelegt."
            + "\n\nVerwerfen? Die Aufrufe der KI sind dann umsonst verbraucht.";

        protected override Task OnloadAsync() => LoadAsync();

        internal async Task LoadAsync() => await Bau.LoadAsync(await Spielanlage.LoadStockAsync());

        public override Task VMSaveAsync() => Task.CompletedTask;

        /// <summary>Stellt die Vorschau auf geänderte Eingaben um. Mit einem ungültigen Auftrag bleibt die letzte stehen.</summary>
        private void Passe()
        {
            if (Eingaben.Auftrag.Themen.Count == 0)
                brett.Leere();
            else if (Problem == null)
                brett.Passe(Eingaben.Auftrag);

            Bau.Zeige();
        }

        private void MeldeStand()
        {
            foreach (var name in new[] { nameof(LeerVisibility), nameof(BauText), nameof(Aufwand) })
                OnPropertyChanged(name);
        }

        public ICommand SuggestThemesCommand => field ??= new AsyncRelayCommand(
            _ => SuggestThemesAsync(), _ => Bau.Verfuegbar && !Bau.Arbeitet && Eingaben.Auftrag.Themen.Count < KiSpielplan.MaxThemen);

        /// <summary>Ergänzt die Themen; was der Spielleiter hingeschrieben hat, bleibt.</summary>
        internal Task SuggestThemesAsync() => Bau.LaufAsync("Die KI sucht Themen …", async ct =>
        {
            var vorher = Eingaben.Auftrag.Themen.Count;
            var antwort = await FrageHilfe(KiSpielthemen.Anfrage(Eingaben.Auftrag), ct);

            Bau.Zaehle(antwort.VerbleibendHeute);
            Eingaben.Themen = KiSpielthemen.Ergaenze(Eingaben.Themen, antwort.Themen);

            return Eingaben.Auftrag.Themen.Count > vorher
                ? "Vorschläge sind eingetragen. Ändere oder streiche, was nicht passt, dann das Spiel bauen."
                : "Die KI hat kein neues Thema gefunden.";
        });

        public ICommand BuildCommand => field ??= new AsyncRelayCommand(_ => BuildAsync(), _ => Bau.KannBauen && brett.Aufrufe > 0);

        internal Task BuildAsync() => Bau.FuelleAsync(brett.Zellen);

        public ICommand CreateCommand => field ??= new AsyncRelayCommand(_ => CreateAsync(), _ => !Bau.Arbeitet && Bau.Fertig > 0 && Problem == null);

        internal async Task CreateAsync()
        {
            await Bau.UebernimmBilderAsync();

            var spiel = KiSpielplan.Spiel(Eingaben.Auftrag, brett.Fragen);

            // Wie bei „Neues Spiel": wer es anlegt, leitet es.
            spiel.ModeratorPlayerId = Session.CurrentModeratorId;

            await Spielanlage.InsertAsync(spiel, [.. brett.Fragen.Select(f => (f.Zelle.Thema.Titel, f.Frage))]);
            Angelegt = spiel;
            Window?.Close();
        }

        /// <summary>Während eines Laufs bricht der Knopf ihn ab, sonst schließt er.</summary>
        public ICommand CancelCommand => field ??= new RelayCommand(_ =>
        {
            if (!Bau.Unterbrich())
                Window?.Close();
        });

        protected override Task OnClosed()
        {
            Bau.Dispose();
            return base.OnClosed();
        }
    }
}
