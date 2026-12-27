using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Bilder;
using Quizzer.Logic.Ki;
using Quizzer.Logic.Spielaufbau;
using Quizzer.Server;
using Quizzer.Views.QuestionTypes.Editorteile;
using System.Collections.ObjectModel;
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
        /// <summary>Ein Spiel ist kein Klick: gebremst wird gewartet, bis Wikimedia wieder antwortet.</summary>
        private static readonly Lazy<IBildersammlung> Standardsammlung = new(() => new Bildersuche { Geduld = 4 });

        private readonly KiSpielbrett brett = new();
        private readonly KiSpielbildablage ablage = new();
        private readonly Dictionary<KiSpielzelle, KiSpielkachel> kacheln = [];
        private KiSpielbau? bau;
        private KiSpielbilder? bilder;
        private CancellationTokenSource? abbruch;
        private int? verbleibend;
        private bool baut;

        public KiSpielViewModel()
        {
            Eingaben.Geaendert += Passe;
            Passe();
        }

        /// <summary>Der Weg zur KI. Tests setzen eine eigene Quelle ein.</summary>
        internal Func<KiEntwurfAnfrage, CancellationToken, Task<KiEntwurfAntwort>> FrageKi { get; set; } = KiZugang.EntwurfAsync;

        internal Func<KiHilfeAnfrage, CancellationToken, Task<KiHilfeAntwort>> FrageHilfe { get; set; } = KiZugang.HilfeAsync;

        internal Func<CancellationToken, Task<KiStatusDto>> FrageStatus { get; set; } = KiZugang.StatusAsync;

        internal IBildersammlung Sammlung { get => field ??= Standardsammlung.Value; set; }

        /// <summary>Claude Code auf diesem Rechner arbeitet ohnehin eine Anfrage nach der anderen ab.</summary>
        internal int Gleichzeitig { get; set; } = KiZugang.ClaudeCode.Aktiv ? 1 : 3;

        public KiSpielEingaben Eingaben { get; } = new();

        public IReadOnlyList<KiSpielspalte> Spalten { get => field; private set { field = value; OnPropertyChanged(); } } = [];

        /// <summary>Was die KI anmerkt.</summary>
        public ObservableCollection<string> Hinweise { get; } = new();

        /// <summary>Das angelegte Spiel; <c>null</c> nach „Abbrechen".</summary>
        public Game? Angelegt { get; private set; }

        public string Status { get => field; private set { field = value; OnPropertyChanged(); } } = "Frage die KI …";

        public bool Verfuegbar { get => field; private set { field = value; OnPropertyChanged(); CommandManager.InvalidateRequerySuggested(); } }

        public bool Arbeitet
        {
            get => field;
            private set
            {
                field = value;
                MeldeStand();
            }
        }

        public bool Bereit => !Arbeitet;

        /// <summary>Fortschritt und „Bilder überspringen" - beim Vorschlagen von Themen gibt es beides nicht.</summary>
        public Visibility BautVisibility => Arbeitet && baut ? Visibility.Visible : Visibility.Collapsed;

        public Visibility LeerVisibility => Spalten.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public int Fertig => brett.Fertig;

        public int Gesamt => brett.Zellen.Count;

        public string Fortschritt => $"{Fertig} von {Gesamt} Fragen fertig";

        private string? Problem => KiSpielplan.Problem(Eingaben.Auftrag);

        public string BauText => Fertig == 0 ? "Spiel bauen" : "Fehlende füllen";

        /// <summary>Was der Knopf kostet, bevor jemand drückt.</summary>
        public string Aufwand
        {
            get
            {
                if (Problem is { } problem)
                    return problem;

                if (brett.Aufrufe == 0)
                    return "Alle Fragen sind da. Durchsehen, dann „Spiel anlegen“.";

                var fehlen = Gesamt - Fertig;
                var text = $"{(fehlen == 1 ? "Eine Frage" : $"{fehlen} Fragen")} in {(brett.Aufrufe == 1 ? "einem Aufruf" : $"{brett.Aufrufe} Aufrufen")} der KI, "
                    + "je Aufruf meist 20 Sekunden bis zwei Minuten.";

                return verbleibend switch
                {
                    null => text,
                    var rest when rest < brett.Aufrufe => $"{text} Heute sind nur noch {rest} frei - was übrig ist, bleibt leer.",
                    var rest => $"{text} Heute sind noch {rest} frei.",
                };
            }
        }

        public bool HasUnsavedChanges => Angelegt == null && Fertig > 0;

        public string DiscardQuestion => $"{(Fertig == 1 ? "Eine Frage ist" : $"{Fertig} Fragen sind")} fertig, das Spiel ist noch nicht angelegt."
            + "\n\nVerwerfen? Die Aufrufe der KI sind dann umsonst verbraucht.";

        protected override Task OnloadAsync() => LoadAsync();

        internal async Task LoadAsync()
        {
            bau = new KiSpielbau((anfrage, ct) => FrageKi(anfrage, ct), KiZugang.IstMeldung) { Gleichzeitig = Gleichzeitig };
            bau.Meldung += Hinweise.Add;
            bau.Kenne(await Spielanlage.LoadStockAsync());

            try
            {
                var s = await FrageStatus(CancellationToken.None);
                (Verfuegbar, verbleibend, Status) = (s.Verfuegbar, s.VerbleibendHeute, s.Verfuegbar ? s.Beschreibung : s.Grund);
            }
            catch (Exception e) when (KiZugang.IstMeldung(e))
            {
                Status = e.Message;
            }

            MeldeStand();
        }

        public override Task VMSaveAsync() => Task.CompletedTask;

        // ---- Vorschau ----

        /// <summary>Stellt die Vorschau auf geänderte Eingaben um. Mit einem ungültigen Auftrag bleibt die letzte stehen.</summary>
        private void Passe()
        {
            if (Problem == null)
                brett.Passe(Eingaben.Auftrag);

            Spalten = Eingaben.Auftrag.Themen.Count == 0
                ? []
                : [.. brett.Zellen.GroupBy(z => z.Plan.Thema).Select(g => new KiSpielspalte(g.Key.Titel, g.Key.Hinweis, [.. g.Select(Kachel)]))];

            foreach (var alt in kacheln.Keys.Where(z => z.Frage == null).Except(brett.Zellen).ToList())
                kacheln.Remove(alt);

            if (Gewaehlt != null && !brett.Zellen.Contains(Gewaehlt.Zelle))
                Waehle(null);

            MeldeStand();
        }

        private KiSpielkachel Kachel(KiSpielzelle zelle)
        {
            if (!kacheln.TryGetValue(zelle, out var kachel))
                kacheln[zelle] = kachel = new KiSpielkachel(zelle, ablage, MeldeStand);

            return kachel;
        }

        public KiSpielkachel? Gewaehlt { get => field; private set { field = value; OnPropertyChanged(); OnPropertyChanged(nameof(GewaehltVisibility)); } }

        public Visibility GewaehltVisibility => Gewaehlt == null ? Visibility.Collapsed : Visibility.Visible;

        public ICommand WaehleCommand => field ??= new RelayCommand(k => Waehle(k as KiSpielkachel));

        private void Waehle(KiSpielkachel? kachel)
        {
            if (Gewaehlt is { } bisher)
                bisher.IstGewaehlt = false;

            Gewaehlt = kachel;

            if (kachel != null)
                kachel.IstGewaehlt = true;
        }

        private void MeldeStand()
        {
            foreach (var name in new[]
                { nameof(Arbeitet), nameof(Bereit), nameof(BautVisibility), nameof(LeerVisibility), nameof(Fertig), nameof(Gesamt), nameof(Fortschritt), nameof(BauText), nameof(Aufwand) })
                OnPropertyChanged(name);

            CommandManager.InvalidateRequerySuggested();
        }

        // ---- Themen vorschlagen ----

        public ICommand SuggestThemesCommand => field ??= new AsyncRelayCommand(
            _ => SuggestThemesAsync(), _ => Verfuegbar && !Arbeitet && Eingaben.Auftrag.Themen.Count < KiSpielplan.MaxThemen);

        /// <summary>Ergänzt die Themen; was der Spielleiter hingeschrieben hat, bleibt.</summary>
        internal Task SuggestThemesAsync() => LaufAsync("Die KI sucht Themen …", async ct =>
        {
            var vorher = Eingaben.Auftrag.Themen.Count;
            var antwort = await FrageHilfe(KiSpielthemen.Anfrage(Eingaben.Auftrag), ct);

            verbleibend = antwort.VerbleibendHeute ?? verbleibend;
            Eingaben.Themen = KiSpielthemen.Ergaenze(Eingaben.Themen, antwort.Themen);

            return Eingaben.Auftrag.Themen.Count > vorher
                ? "Vorschläge sind eingetragen. Ändere oder streiche, was nicht passt, dann das Spiel bauen."
                : "Die KI hat kein neues Thema gefunden.";
        });

        // ---- Bauen ----

        public ICommand BuildCommand => field ??= new AsyncRelayCommand(_ => BuildAsync(), _ => KannBauen && brett.Aufrufe > 0);

        private bool KannBauen => Verfuegbar && !Arbeitet && Problem == null;

        /// <summary>Füllt, was noch leer ist. Fertiges bleibt stehen.</summary>
        internal Task BuildAsync() => FuelleAsync(brett.Zellen);

        public ICommand RedraftCommand => field ??= new AsyncRelayCommand(
            k => RedraftAsync(k is KiSpielkachel kachel ? [kachel.Zelle] : []), k => KannBauen && k is KiSpielkachel);

        public ICommand RedraftColumnCommand => field ??= new AsyncRelayCommand(
            s => RedraftAsync(s is KiSpielspalte spalte ? [.. spalte.Kacheln.Select(k => k.Zelle)] : []), s => KannBauen && s is KiSpielspalte);

        /// <summary>Andere Fragen für diese Zellen. Kommt keine neue, bleibt die alte.</summary>
        internal async Task RedraftAsync(IReadOnlyCollection<KiSpielzelle> zellen)
        {
            var bisher = zellen.Where(z => z.Frage != null).Select(z => (Zelle: z, Zurueck: z.Sichere())).ToList();

            foreach (var (zelle, _) in bisher)
                bau!.Verwirf(zelle);

            await FuelleAsync(zellen);

            var ohneErsatz = bisher.Where(b => b.Zelle.Frage == null).ToList();
            ohneErsatz.ForEach(b => b.Zurueck());

            if (ohneErsatz.Count > 0)
                Status += ohneErsatz.Count == 1 ? " Die bisherige Frage bleibt stehen." : $" {ohneErsatz.Count} bisherige Fragen bleiben stehen.";
        }

        private async Task FuelleAsync(IReadOnlyCollection<KiSpielzelle> ziele)
        {
            using var suche = bilder = Eingaben.Bilder ? new KiSpielbilder(Sammlung, ablage.LegeAsync, Bildablage.IstMeldung) : null;
            bau!.Bilder = bilder;
            baut = true;

            try
            {
                await LaufAsync("Die KI schreibt die Fragen. Was fertig ist, kannst du schon durchsehen.", async ct =>
                {
                    var grund = await bau.FuelleAsync(Eingaben.Auftrag, brett.Zellen, ziele, ct);

                    if (suche?.Ausfall is { } ausfall)
                        Hinweise.Add("Ohne weitere Bilder: " + ausfall);

                    return Ergebnis(grund);
                });
            }
            finally
            {
                verbleibend = bau.VerbleibendHeute ?? verbleibend;
                (bau.Bilder, bilder, baut) = (null, null, false);
                MeldeStand();
            }
        }

        /// <summary>Eine Arbeit der KI samt Abbrechen und verständlicher Meldung. Liefert die Arbeit einen Text, steht er oben.</summary>
        private async Task LaufAsync(string ansage, Func<CancellationToken, Task<string>> arbeit)
        {
            Hinweise.Clear();
            using var quelle = abbruch = new CancellationTokenSource();
            Status = ansage;
            Arbeitet = true;

            try
            {
                Status = await arbeit(quelle.Token);
            }
            catch (OperationCanceledException)
            {
                Status = Fertig == 0 ? "Abgebrochen." : $"Abgebrochen. {Fortschritt}, und die bleiben.";
            }
            catch (Exception e) when (KiZugang.IstMeldung(e))
            {
                Status = e.Message;
            }
            finally
            {
                abbruch = null;
                Arbeitet = false;
            }
        }

        private string Ergebnis(string? grund)
        {
            if (grund != null)
                return Fertig == 0 ? grund : $"{grund} {Fortschritt}, und die bleiben.";

            return Fertig == Gesamt
                ? "Fertig. Jede Zelle anklicken und durchsehen, dann das Spiel anlegen."
                : $"{Fortschritt}. Leere Zellen lassen sich noch einmal füllen - oder später im Spielaufbau.";
        }

        /// <summary>Nimmt nur die Bilder weg, die noch fehlen; die Fragen kommen weiter.</summary>
        public ICommand SkipPicturesCommand => field ??= new RelayCommand(_ => bilder?.SchalteAus(), _ => bilder is { Aus: false });

        public ICommand ClearCommand => field ??= new RelayCommand(
            k => bau!.Verwirf(((KiSpielkachel)k!).Zelle), k => !Arbeitet && k is KiSpielkachel { Zelle.Frage: not null });

        // ---- Anlegen, Abbrechen ----

        public ICommand CreateCommand => field ??= new AsyncRelayCommand(_ => CreateAsync(), _ => !Arbeitet && Fertig > 0 && Problem == null);

        internal async Task CreateAsync()
        {
            var auftrag = Eingaben.Auftrag;
            var dateien = brett.Zellen.SelectMany(z => z.Bilder).Select(b => b.Datei).ToList();
            await Task.Run(() => ablage.Uebernimm(dateien));

            var spiel = KiSpielplan.Spiel(auftrag, brett.Fragen);

            // Wie bei „Neues Spiel": wer es anlegt, leitet es.
            spiel.ModeratorPlayerId = Session.CurrentModeratorId;

            await Spielanlage.InsertAsync(spiel, [.. brett.Fragen.Select(f => (f.Zelle.Thema.Titel, f.Frage))]);
            Angelegt = spiel;
            Window?.Close();
        }

        /// <summary>Während eines Laufs bricht der Knopf ihn ab, sonst schließt er.</summary>
        public ICommand CancelCommand => field ??= new RelayCommand(_ =>
        {
            if (abbruch != null)
                abbruch.Cancel();
            else
                Window?.Close();
        });

        protected override Task OnClosed()
        {
            RaeumeAuf();
            return base.OnClosed();
        }

        /// <summary>Der laufende Auftrag soll nicht weiterzählen, und die Bilder im Temp-Ordner braucht niemand mehr.</summary>
        internal void RaeumeAuf()
        {
            abbruch?.Cancel();
            ablage.Dispose();
        }
    }
}
