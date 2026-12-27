using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Katalog;
using Quizzer.Server;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.Fragenkatalog
{
    /// <summary>
    /// Viele Fragen auf einmal von der KI prüfen lassen (M81), portionsweise. An den Fragen ändert die KI nichts; „geprüft" setzt nur,
    /// wer selbst nachgesehen hat - deshalb stehen Frage und Lösung daneben, und angehakt ist nichts.
    /// </summary>
    public sealed class KiFragenpruefungViewModel : ViewModelBase
    {
        /// <summary>Mehr auf einmal sieht niemand durch, und je zehn Fragen sind ein Aufruf.</summary>
        internal const int MaxZeilen = 200;

        private readonly Func<QuestionBase, Task> bearbeite;
        private readonly int uebrig;

        /// <param name="fragen">Die Auswahl, in der Reihenfolge der Liste.</param>
        /// <param name="bearbeite">Öffnet den Editor und kehrt zurück, wenn er zu ist.</param>
        public KiFragenpruefungViewModel(IReadOnlyCollection<QuestionBase> fragen, Func<QuestionBase, Task> bearbeite)
        {
            this.bearbeite = bearbeite;
            var pruefbar = fragen.Where(f => KiFragenleser.Kennt(f.Typ)).ToList();

            Zeilen = [.. pruefbar.Take(MaxZeilen).Select(f => new KiPruefzeile(f))];
            uebrig = pruefbar.Count - Zeilen.Count;
            Lauf.Status = Aufwand;
        }

        /// <summary>Der Weg zur KI. Tests setzen eine eigene Quelle ein.</summary>
        internal Func<KiHilfeAnfrage, CancellationToken, Task<KiHilfeAntwort>> FrageKi { get; set; } = KiZugang.HilfeAsync;

        public KiLauf Lauf { get; } = new();

        public ObservableCollection<KiPruefzeile> Zeilen { get; }

        public string Ueberschrift => Zeilen.Count == 1 ? "1 Frage mit KI prüfen" : $"{Zeilen.Count} Fragen mit KI prüfen";

        protected override Task OnloadAsync() => Task.CompletedTask;

        public override Task VMSaveAsync() => Task.CompletedTask;

        /// <summary>Zugemacht mitten in der Anfrage: sie soll nicht weiterzählen.</summary>
        protected override Task OnClosed()
        {
            Lauf.Beende();
            return base.OnClosed();
        }

        public ICommand CloseCommand => field ??= new RelayCommand(_ => Window?.Close());

        private string Aufwand
        {
            get
            {
                var aufrufe = (Zeilen.Count(z => !z.IstGeprueft) + KiHilfeAnfrage.MaxFragen - 1) / KiHilfeAnfrage.MaxFragen;

                return (aufrufe, uebrig) switch
                {
                    (0, _) => Zeilen.Count == 0 ? "Hier gibt es nichts zu prüfen: Minispiele haben keine Fakten." : "Alle Fragen sind geprüft.",
                    (1, 0) => "Braucht einen Aufruf der KI, meist unter einer Minute.",
                    (_, 0) => $"Braucht {aufrufe} Aufrufe der KI, je etwa eine halbe bis eine Minute.",
                    _ => $"Braucht {aufrufe} Aufrufe der KI. Das sind die ersten {MaxZeilen} Fragen, {uebrig} weitere bleiben für den nächsten Durchgang.",
                };
            }
        }

        /// <summary>Nach einem Abbruch oder am Tageslimit geht es mit den übrigen weiter.</summary>
        public ICommand PruefenCommand => field ??= new AsyncRelayCommand(_ => PruefenAsync(), _ => !Lauf.Arbeitet && Zeilen.Any(z => !z.IstGeprueft));

        internal Task PruefenAsync() => Lauf.LaufeAsync("Die KI prüft Fakten, Eindeutigkeit und Schwierigkeit …", async ct =>
        {
            var portionen = Zeilen.Where(z => !z.IstGeprueft).Chunk(KiHilfeAnfrage.MaxFragen).ToList();
            int? rest = null;

            for (var i = 0; i < portionen.Count; i++)
            {
                if (portionen.Count > 1)
                    Lauf.Status = $"Die KI prüft, Aufruf {i + 1} von {portionen.Count} …";

                rest = await PruefeAsync(portionen[i], ct);
            }

            var auffaellig = Zeilen.Count(z => z.IstAuffaellig);
            Lauf.Status = (auffaellig == 0 ? "Nichts zu beanstanden" : auffaellig == 1 ? "Eine Frage solltest du dir ansehen" : $"{auffaellig} Fragen solltest du dir ansehen")
                + KiZugang.Rest(rest) + ". Auch die KI irrt sich - bei Zweifeln nachsehen.";
        });

        private async Task<int?> PruefeAsync(KiPruefzeile[] portion, CancellationToken ct)
        {
            await LadeAsync(portion);
            var gefragt = portion.Where(Zeilen.Contains).Select((zeile, i) => (Zeile: zeile, Kennung: $"F{i + 1}")).ToList();

            if (gefragt.Count == 0)
                return null;

            var antwort = await FrageKi(new KiHilfeAnfrage
            {
                Art = KiHilfeArt.FragePruefen, Fragen = [.. gefragt.Select(g => KiFragenleser.Lies(g.Zeile.Frage, g.Kennung))],
            }, ct);

            foreach (var (zeile, kennung) in gefragt)
                zeile.Setze(antwort.Befunde.Where(b => b.Kennung == kennung), antwort.Einschaetzungen.FirstOrDefault(e => e.Kennung == kennung));

            Filtere();
            return antwort.VerbleibendHeute;
        }

        /// <summary>Frisch und samt Schritten; was inzwischen gelöscht ist, verschwindet hier.</summary>
        private async Task LadeAsync(IReadOnlyCollection<KiPruefzeile> zeilen)
        {
            using var ctrl = new QuestionBasesController();
            var geladen = await ctrl.GetManyAsync(zeilen.Select(z => z.Frage.Id));

            foreach (var zeile in zeilen)
            {
                if (geladen.TryGetValue(zeile.Frage.Id, out var frage))
                    zeile.Zeige(frage);
                else
                    Zeilen.Remove(zeile);
            }

            OnPropertyChanged(nameof(Ueberschrift));
            Filtere();
        }

        /// <summary>Lässt nur stehen, was noch Arbeit macht: Auffälliges und noch nicht Geprüftes.</summary>
        public bool UnauffaelligeAusblenden { get => field; set { field = value; OnPropertyChanged(); Filtere(); } }

        private void Filtere()
        {
            foreach (var zeile in Zeilen)
                zeile.Visibility = UnauffaelligeAusblenden && zeile is { IstGeprueft: true, IstAuffaellig: false } ? Visibility.Collapsed : Visibility.Visible;
        }

        public ICommand OeffnenCommand => field ??= new AsyncRelayCommand(p => OeffneAsync((KiPruefzeile)p!), _ => !Lauf.Arbeitet);

        internal async Task OeffneAsync(KiPruefzeile zeile)
        {
            await bearbeite(zeile.Frage);
            await LadeAsync([zeile]);
            Lauf.Status = Aufwand;
        }

        public ICommand BestaetigenCommand => field ??= new AsyncRelayCommand(_ => BestaetigeAsync(), _ => !Lauf.Arbeitet && Zeilen.Any(z => z.Gewaehlt));

        internal async Task BestaetigeAsync()
        {
            var gewaehlt = Zeilen.Where(z => z.Gewaehlt).ToList();
            var ergebnis = await SammelaenderungSpeicher.ApplyAsync([.. gewaehlt.Select(z => z.Frage.Id)], new Sammelaenderung(FaktenGeprueft: true), Schreibrecht.Mitglied);

            gewaehlt.ForEach(z => z.Gewaehlt = false);
            await LadeAsync(gewaehlt);

            Lauf.Status = (ergebnis.Geaendert == 1 ? "Eine Frage ist" : $"{ergebnis.Geaendert} Fragen sind") + " als geprüft gekennzeichnet."
                + (ergebnis.Fremd > 0 ? $" {ergebnis.Fremd} gehören anderen Spielleitern und blieben, wie sie sind." : string.Empty);
        }
    }
}
