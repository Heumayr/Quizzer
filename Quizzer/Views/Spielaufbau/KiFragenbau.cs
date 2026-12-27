using Quizzer.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Bilder;
using Quizzer.Logic.Ki;
using Quizzer.Server;
using Quizzer.Views.QuestionTypes.Editorteile;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Was „Spiel mit KI bauen" und „Lücken mit KI füllen" gemeinsam haben (M80): die Zellen zeigen, füllen, einzeln tauschen oder
    /// leeren, samt Bildern, Fortschritt und Abbrechen. Welche Zellen das sind und was gespeichert wird, sagt das Fenster.
    /// </summary>
    public sealed class KiFragenbau : UcViewModelBase, IDisposable
    {
        /// <summary>Ein Spiel ist kein Klick: gebremst wird gewartet, bis Wikimedia wieder antwortet.</summary>
        private static readonly Lazy<IBildersammlung> Standardsammlung = new(() => new Bildersuche { Geduld = 4 });

        private readonly KiSpielbildablage ablage = new();
        private readonly Dictionary<KiSpielzelle, KiSpielkachel> kacheln = [];
        private KiSpielbau? bau;
        private KiSpielbilder? bilder;
        private CancellationTokenSource? abbruch;
        private bool baut;

        /// <summary>Der Auftrag nach den Eingaben im Fenster.</summary>
        public required Func<KiSpielauftrag> Auftrag { get; init; }

        /// <summary>Alle Zellen, spaltenweise von oben nach unten.</summary>
        public required Func<IReadOnlyList<KiSpielzelle>> Zellen { get; init; }

        /// <summary>Was einem Lauf im Weg steht - oder <c>null</c>.</summary>
        public Func<string?> Problem { get; init; } = () => null;

        /// <summary>Der Weg zur KI. Tests setzen eine eigene Quelle ein.</summary>
        internal Func<KiEntwurfAnfrage, CancellationToken, Task<KiEntwurfAntwort>> FrageKi { get; set; } = KiZugang.EntwurfAsync;

        internal Func<CancellationToken, Task<KiStatusDto>> FrageStatus { get; set; } = KiZugang.StatusAsync;

        internal IBildersammlung Sammlung { get => field ??= Standardsammlung.Value; set; }

        /// <summary>Claude Code auf diesem Rechner arbeitet ohnehin eine Anfrage nach der anderen ab.</summary>
        internal int Gleichzeitig { get; set; } = KiZugang.ClaudeCode.Aktiv ? 1 : 3;

        /// <summary>Nach jeder Änderung an den Zellen, am Lauf oder am Tageslimit.</summary>
        internal event Action? Geaendert;

        public IReadOnlyList<KiSpielspalte> Spalten { get => field; private set { field = value; OnPropertyChanged(); } } = [];

        /// <summary>Was die KI anmerkt.</summary>
        public ObservableCollection<string> Hinweise { get; } = new();

        public string Status { get => field; private set { field = value; OnPropertyChanged(); } } = "Frage die KI …";

        public bool Verfuegbar { get; private set; }

        /// <summary>Aufrufe, die heute noch frei sind; <c>null</c> ohne Tageslimit.</summary>
        internal int? Verbleibend { get; private set; }

        public bool Arbeitet { get; private set; }

        public bool Bereit => !Arbeitet;

        /// <summary>Fortschritt und „Bilder überspringen" - beim Vorschlagen von Themen gibt es beides nicht.</summary>
        public Visibility BautVisibility => Arbeitet && baut ? Visibility.Visible : Visibility.Collapsed;

        public int Fertig => Zellen().Count(z => z.Stand == KiZellenstand.Fertig);

        public int Gesamt => Zellen().Count;

        public string Fortschritt => $"{Fertig} von {Gesamt} Fragen fertig";

        internal bool KannBauen => Verfuegbar && !Arbeitet && Problem() == null;

        internal async Task LoadAsync(Fragenbestand bestand)
        {
            bau = new KiSpielbau((anfrage, ct) => FrageKi(anfrage, ct), KiZugang.IstMeldung) { Gleichzeitig = Gleichzeitig };
            bau.Meldung += Hinweise.Add;
            bau.Kenne(bestand);

            try
            {
                var s = await FrageStatus(CancellationToken.None);
                (Verfuegbar, Verbleibend, Status) = (s.Verfuegbar, s.VerbleibendHeute, s.Verfuegbar ? s.Beschreibung : s.Grund);
            }
            catch (Exception e) when (KiZugang.IstMeldung(e))
            {
                Status = e.Message;
            }

            Melde();
        }

        /// <summary>Welche Fragen es zu einem Thema schon gibt, wenn seine Kategorie anders heißt.</summary>
        internal void Kenne(string thema, IEnumerable<string> vorhanden) => bau!.Kenne(thema, vorhanden);

        /// <summary>Was so viele Fragen kosten, bevor jemand drückt.</summary>
        internal string Kosten(int fragen, int aufrufe)
        {
            var text = $"{(fragen == 1 ? "Eine Frage" : $"{fragen} Fragen")} in {(aufrufe == 1 ? "einem Aufruf" : $"{aufrufe} Aufrufen")} der KI, "
                + "je Aufruf meist 20 Sekunden bis zwei Minuten.";

            return Verbleibend switch
            {
                null => text,
                var rest when rest < aufrufe => $"{text} Heute sind nur noch {rest} frei - was übrig ist, bleibt leer.",
                var rest => $"{text} Heute sind noch {rest} frei.",
            };
        }

        // ---- Vorschau ----

        /// <summary>Zeigt die Zellen neu an. Eine Zelle, die es schon gab, behält ihre Kachel.</summary>
        internal void Zeige()
        {
            var zellen = Zellen();
            Spalten = [.. zellen.GroupBy(z => z.Plan.X).Select(g => new KiSpielspalte(g.First().Plan.Thema.Titel, [.. g.Select(Kachel)]))];

            foreach (var alt in kacheln.Keys.Where(z => z.Frage == null).Except(zellen).ToList())
                kacheln.Remove(alt);

            if (Gewaehlt != null && !zellen.Contains(Gewaehlt.Zelle))
                Waehle(null);

            Melde();
        }

        private KiSpielkachel Kachel(KiSpielzelle zelle)
        {
            if (!kacheln.TryGetValue(zelle, out var kachel))
                kacheln[zelle] = kachel = new KiSpielkachel(zelle, ablage, Melde);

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

        private void Melde()
        {
            foreach (var name in new[] { nameof(Verfuegbar), nameof(Arbeitet), nameof(Bereit), nameof(BautVisibility), nameof(Fertig), nameof(Gesamt), nameof(Fortschritt) })
                OnPropertyChanged(name);

            Geaendert?.Invoke();
            CommandManager.InvalidateRequerySuggested();
        }

        // ---- Füllen ----

        /// <summary>Andere Fragen für diese Zellen. Kommt keine neue, bleibt die alte.</summary>
        public ICommand RedraftCommand => field ??= new AsyncRelayCommand(
            k => RedraftAsync(k is KiSpielkachel kachel ? [kachel.Zelle] : []), k => KannBauen && k is KiSpielkachel);

        public ICommand RedraftColumnCommand => field ??= new AsyncRelayCommand(
            s => RedraftAsync(s is KiSpielspalte spalte ? [.. spalte.Kacheln.Select(k => k.Zelle)] : []), s => KannBauen && s is KiSpielspalte);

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

        /// <summary>Füllt, was unter den Zielen leer ist. Fertiges bleibt stehen.</summary>
        internal async Task FuelleAsync(IReadOnlyCollection<KiSpielzelle> ziele)
        {
            var auftrag = Auftrag();
            using var suche = bilder = auftrag.Bilder ? new KiSpielbilder(Sammlung, ablage.LegeAsync, Bildablage.IstMeldung) : null;
            bau!.Bilder = bilder;
            baut = true;

            try
            {
                await LaufAsync("Die KI schreibt die Fragen. Was fertig ist, kannst du schon durchsehen.", async ct =>
                {
                    var grund = await bau.FuelleAsync(auftrag, Zellen(), ziele, ct);

                    if (suche?.Ausfall is { } ausfall)
                        Hinweise.Add("Ohne weitere Bilder: " + ausfall);

                    return Ergebnis(grund);
                });
            }
            finally
            {
                Verbleibend = bau.VerbleibendHeute ?? Verbleibend;
                (bau.Bilder, bilder, baut) = (null, null, false);
                Melde();
            }
        }

        private string Ergebnis(string? grund)
        {
            if (grund != null)
                return Fertig == 0 ? grund : $"{grund} {Fortschritt}, und die bleiben.";

            return Fertig == Gesamt
                ? "Fertig. Jede Zelle anklicken und durchsehen, bevor du die Fragen übernimmst."
                : $"{Fortschritt}. Leere Zellen lassen sich noch einmal füllen.";
        }

        /// <summary>Eine Arbeit der KI samt Abbrechen und verständlicher Meldung. Was sie liefert, steht danach oben.</summary>
        internal async Task LaufAsync(string ansage, Func<CancellationToken, Task<string>> arbeit)
        {
            Hinweise.Clear();
            using var quelle = abbruch = new CancellationTokenSource();
            Status = ansage;
            Arbeitet = true;
            Melde();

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
                Melde();
            }
        }

        internal void Zaehle(int? verbleibendHeute) => Verbleibend = verbleibendHeute ?? Verbleibend;

        /// <summary>Nimmt nur die Bilder weg, die noch fehlen; die Fragen kommen weiter.</summary>
        public ICommand SkipPicturesCommand => field ??= new RelayCommand(_ => bilder?.SchalteAus(), _ => bilder is { Aus: false });

        public ICommand ClearCommand => field ??= new RelayCommand(
            k => bau!.Verwirf(((KiSpielkachel)k!).Zelle), k => !Arbeitet && k is KiSpielkachel { Zelle.Frage: not null });

        // ---- Übernehmen, Abbrechen ----

        /// <summary>Bringt die Bilder der fertigen Fragen zu den anderen Medien - vor dem Speichern der Fragen.</summary>
        internal Task UebernimmBilderAsync()
        {
            var dateien = Zellen().SelectMany(z => z.Bilder).Select(b => b.Datei).ToList();
            return Task.Run(() => ablage.Uebernimm(dateien));
        }

        /// <summary>Bricht einen laufenden Lauf ab; <c>false</c>: es lief keiner.</summary>
        internal bool Unterbrich()
        {
            abbruch?.Cancel();
            return abbruch != null;
        }

        /// <summary>Der laufende Auftrag soll nicht weiterzählen, und die Bilder im Temp-Ordner braucht niemand mehr.</summary>
        public void Dispose()
        {
            abbruch?.Cancel();
            ablage.Dispose();
        }
    }
}
