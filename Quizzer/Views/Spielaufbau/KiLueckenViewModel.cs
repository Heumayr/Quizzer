using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Ki;
using Quizzer.Logic.Spielaufbau;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// „Lücken mit KI füllen" (M51, Nummer 11; mit Bildern seit M80): Spalten ankreuzen, die Fragen samt Bildern entstehen auf ihren
    /// Zellen, durchsehen, übernehmen. Übernommene Fragen bleiben als ungeprüft gekennzeichnet und stehen damit in der Prüfliste.
    /// </summary>
    public sealed class KiLueckenViewModel : ViewModelBase, IHasUnsavedChanges
    {
        /// <summary>Eine Spalte mit leeren Zellen, zum Ankreuzen.</summary>
        public sealed class Spaltenwahl(Lueckenspalte spalte, Action geaendert)
        {
            private bool gewaehlt = true;

            public Lueckenspalte Spalte { get; } = spalte;

            public string Text => $"{Spalte.Thema}: {(Spalte.Zellen.Count == 1 ? "1 leere Zelle" : $"{Spalte.Zellen.Count} leere Zellen")}"
                + (Spalte.KategorieId == null ? " · neue Kategorie" : string.Empty);

            public bool Gewaehlt
            {
                get => gewaehlt;
                set { gewaehlt = value; geaendert(); }
            }
        }

        private sealed record Luecke(Lueckenspalte Spalte, GameGridCoordinate Zelle, KiSpielzelle Inhalt);

        private readonly ISpielaufbauFenster fenster;
        private IReadOnlyList<Luecke> luecken = [];

        public KiLueckenViewModel(ISpielaufbauFenster fenster)
        {
            this.fenster = fenster;
            Bau = new KiFragenbau { Auftrag = Auftrag, Zellen = () => [.. luecken.Select(l => l.Inhalt)] };
            Bau.Geaendert += () => OnPropertyChanged(nameof(Aufwand));
        }

        public KiFragenbau Bau { get; }

        public ObservableCollection<Spaltenwahl> Spalten { get; } = new();

        /// <summary>Was schon beim Planen auffiel, etwa eine Spalte ohne Überschrift.</summary>
        public ObservableCollection<string> Hinweise { get; } = new();

        public string Wuensche { get => field; set { field = value ?? string.Empty; OnPropertyChanged(); } } = string.Empty;

        public bool Bilder { get => field; set { field = value; OnPropertyChanged(); } } = true;

        private KiSpielauftrag Auftrag() => KiLuecken.Auftrag(fenster.Spiel!, luecken.Select(l => l.Spalte).Distinct(), Bilder, Wuensche);

        /// <summary>Was das Entwerfen kostet, bevor jemand drückt.</summary>
        public string Aufwand
        {
            get
            {
                var offen = Offen();

                if (offen.Count > 0)
                    return Bau.Kosten(offen.Count, offen.GroupBy(z => z.Plan.X).Sum(g => KiSpielplan.Aufrufe(g.Count())));

                return Bau.Fertig > 0 ? "Alles gefüllt. Durchsehen, dann „Übernehmen“." : "Keine Spalte mit offenen Zellen angekreuzt.";
            }
        }

        public bool HasUnsavedChanges => Bau.Fertig > 0;

        public string DiscardQuestion => $"{(Bau.Fertig == 1 ? "Eine Frage ist" : $"{Bau.Fertig} Fragen sind")} noch nicht übernommen."
            + "\n\nVerwerfen? Die Aufrufe der KI sind dann umsonst verbraucht.";

        protected override Task OnloadAsync() => LoadAsync();

        internal async Task LoadAsync()
        {
            var bestand = await Spielanlage.LoadStockAsync(fenster.Spiel?.Id);
            PlaneSpalten(bestand);
            await Bau.LoadAsync(bestand);

            foreach (var spalte in Spalten.Select(s => s.Spalte))
                Bau.Kenne(spalte.Thema, bestand.Fragen.Where(f => f.CategoryId == spalte.KategorieId).Select(f => f.Designation));
        }

        public override Task VMSaveAsync() => Task.CompletedTask;

        private void PlaneSpalten(Fragenbestand bestand)
        {
            if (fenster.Spiel is not { } spiel)
                return;

            var plan = KiLuecken.Plane(spiel, bestand.Kategorien);
            var auftrag = KiLuecken.Auftrag(spiel, plan.Spalten, bilder: true, string.Empty);

            luecken = [.. from spalte in plan.Spalten
                          from zelle in spalte.Zellen
                          select new Luecke(spalte, zelle, new KiSpielzelle(KiLuecken.Zellenplan(spiel, auftrag, spalte.Thema, zelle)))];

            Spalten.Clear();
            foreach (var spalte in plan.Spalten)
                Spalten.Add(new Spaltenwahl(spalte, () => OnPropertyChanged(nameof(Aufwand))));

            Hinweise.Clear();
            foreach (var hinweis in plan.Hinweise)
                Hinweise.Add(hinweis);

            Bau.Zeige();
        }

        /// <summary>Die leeren Zellen der angekreuzten Spalten.</summary>
        private List<KiSpielzelle> Offen()
        {
            var gewaehlt = Spalten.Where(s => s.Gewaehlt).Select(s => s.Spalte).ToHashSet();
            return [.. luecken.Where(l => gewaehlt.Contains(l.Spalte) && l.Inhalt.Frage == null).Select(l => l.Inhalt)];
        }

        public ICommand DraftCommand => field ??= new AsyncRelayCommand(_ => DraftAsync(), _ => Bau.KannBauen && Offen().Count > 0);

        internal Task DraftAsync() => Bau.FuelleAsync(Offen());

        public ICommand AcceptCommand => field ??= new AsyncRelayCommand(_ => AcceptAsync(), _ => !Bau.Arbeitet && Bau.Fertig > 0);

        internal async Task AcceptAsync()
        {
            if (fenster.Spiel is not { } spiel)
                return;

            var fertig = luecken.Where(l => l.Inhalt.Stand == KiZellenstand.Fertig)
                .Select(l => (l.Spalte, new SpielfeldFueller.Belegung(l.Zelle, l.Inhalt.Frage!))).ToList();

            await Bau.UebernimmBilderAsync();
            await fenster.RunLockedAsync(() => Spielanlage.StoreDraftsAsync(spiel, fertig));
            await fenster.RefreshCellsAsync();

            luecken = [];
            Window?.Close();
        }

        /// <summary>Während einer Anfrage bricht der Knopf sie ab, sonst schließt er.</summary>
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
