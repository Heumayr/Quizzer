using Quizzer.Base;
using Quizzer.Client;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Spielaufbau;
using Quizzer.Server;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// „Lücken mit KI füllen" (M51, Nummer 11): je Spalte Entwürfe für die leeren Zellen holen, durchsehen, übernehmen.
    /// Übernommene Fragen bleiben als ungeprüft gekennzeichnet und stehen damit in der Prüfliste.
    /// </summary>
    public sealed class KiLueckenViewModel(ISpielaufbauFenster fenster) : ViewModelBase, IHasUnsavedChanges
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

        /// <summary>Ein Entwurf auf seiner Zelle.</summary>
        public sealed class Entwurfszeile(Lueckenspalte spalte, SpielfeldFueller.Belegung belegung, KiFrageEntwurf entwurf)
        {
            public Lueckenspalte Spalte { get; } = spalte;

            public SpielfeldFueller.Belegung Belegung { get; } = belegung;

            public bool Gewaehlt { get; set; } = true;

            public string Kopf => $"{Spalte.Thema}, Zeile {Belegung.Zelle.Y + 1} · {QuestionTypeProfiles.For(entwurf.Typ).DisplayName} · {Belegung.Frage.Points} Punkte";

            public string Fragetext => entwurf.Fragetext;

            public string Inhalt => new QuestionTypes.KiEntwurfViewModel.Vorschlag(entwurf).Inhalt;

            public string Quellen => entwurf.Quellen.Count == 0 ? string.Empty : "Quellen: " + string.Join(", ", entwurf.Quellen);
        }

        private Fragenbestand? bestand;
        private CancellationTokenSource? abbruch;
        private int? verbleibend;

        /// <summary>Der Weg zur KI des Servers. Tests setzen eine eigene Quelle ein.</summary>
        internal Func<KiEntwurfAnfrage, CancellationToken, Task<KiEntwurfAntwort>>? FrageKi { get; set; }
            = ServerSession.Api is { } api ? api.PostKiEntwurfAsync : null;

        internal Func<CancellationToken, Task<KiStatusDto>>? FrageStatus { get; set; }
            = ServerSession.Api is { } api ? api.GetKiStatusAsync : null;

        public ObservableCollection<Spaltenwahl> Spalten { get; } = new();

        public ObservableCollection<Entwurfszeile> Entwuerfe { get; } = new();

        public ObservableCollection<string> Hinweise { get; } = new();

        public string Status { get => field; private set { field = value; OnPropertyChanged(); } } = "Frage den Server …";

        public bool Verfuegbar { get => field; private set { field = value; OnPropertyChanged(); CommandManager.InvalidateRequerySuggested(); } }

        public bool Arbeitet
        {
            get => field;
            private set
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ArbeitetVisibility));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public Visibility ArbeitetVisibility => Arbeitet ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Was das Entwerfen kostet, bevor jemand drückt.</summary>
        public string Aufwand
        {
            get
            {
                var aufrufe = Offen().Sum(KiLuecken.Aufrufe);

                return aufrufe == 0
                    ? "Keine Spalte mit offenen Zellen angekreuzt."
                    : $"Braucht {(aufrufe == 1 ? "einen Aufruf" : $"{aufrufe} Aufrufe")} der KI"
                        + (verbleibend is { } rest ? $", heute sind noch {rest} frei." : ".");
            }
        }

        public bool HasUnsavedChanges => Entwuerfe.Count > 0;

        public string DiscardQuestion => $"{(Entwuerfe.Count == 1 ? "Ein Entwurf ist" : $"{Entwuerfe.Count} Entwürfe sind")} noch nicht übernommen."
            + "\n\nVerwerfen? Die Aufrufe der KI sind dann umsonst verbraucht.";

        internal async Task LoadAsync()
        {
            bestand = await Spielanlage.LoadStockAsync(fenster.Spiel?.Id);
            PlaneSpalten();

            if (FrageStatus == null || FrageKi == null)
            {
                Status = "Nur im Servermodus: die KI richtet der Admin am Server ein.";
                return;
            }

            try
            {
                var s = await FrageStatus(CancellationToken.None);
                Verfuegbar = s.Verfuegbar;
                verbleibend = s.VerbleibendHeute;
                Status = s.Verfuegbar ? s.Beschreibung : s.Grund;
            }
            catch (Exception e) when (e is ApiException or ServerUnreachableException)
            {
                Status = e.Message;
            }

            OnPropertyChanged(nameof(Aufwand));
        }

        protected override Task OnloadAsync() => LoadAsync();

        public override Task VMSaveAsync() => Task.CompletedTask;

        private void PlaneSpalten()
        {
            if (fenster.Spiel is not { } spiel || bestand == null)
                return;

            var plan = KiLuecken.Plane(spiel, bestand.Kategorien);

            Spalten.Clear();
            foreach (var spalte in plan.Spalten)
                Spalten.Add(new Spaltenwahl(spalte, () => OnPropertyChanged(nameof(Aufwand))));

            Hinweise.Clear();
            foreach (var hinweis in plan.Hinweise)
                Hinweise.Add(hinweis);

            OnPropertyChanged(nameof(Aufwand));
        }

        /// <summary>Die angekreuzten Spalten, nur mit den Zellen, für die noch kein angekreuzter Entwurf dasteht.</summary>
        private List<Lueckenspalte> Offen()
        {
            var versorgt = Entwuerfe.Where(e => e.Gewaehlt).Select(e => e.Belegung.Zelle).ToHashSet();

            return Spalten.Where(s => s.Gewaehlt)
                .Select(s => s.Spalte with { Zellen = s.Spalte.Zellen.Where(z => !versorgt.Contains(z)).ToList() })
                .Where(s => s.Zellen.Count > 0)
                .ToList();
        }

        // ---- Entwerfen ----

        public ICommand DraftCommand => field ??= new AsyncRelayCommand(_ => DraftAsync(), _ => Verfuegbar && !Arbeitet && Offen().Count > 0);

        /// <summary>Holt die Entwürfe Portion für Portion. Was schon da ist, bleibt auch nach Abbruch oder Fehler stehen.</summary>
        internal async Task DraftAsync()
        {
            if (FrageKi == null || bestand == null || fenster.Spiel is not { } spiel)
                return;

            var portionen = Offen().SelectMany(s => KiLuecken.Portionen(s).Select(p => (Spalte: s, Zellen: p))).ToList();
            var abgewaehlt = Entwuerfe.Where(e => !e.Gewaehlt).ToList();
            var vergleich = bestand.Fragen.Concat(Entwuerfe.Select(e => e.Belegung.Frage)).Select(Kandidat).ToList();

            foreach (var zeile in abgewaehlt)
                Entwuerfe.Remove(zeile);

            Hinweise.Clear();
            using var quelle = abbruch = new CancellationTokenSource();
            Arbeitet = true;

            try
            {
                for (var i = 0; i < portionen.Count; i++)
                {
                    var (spalte, zellen) = portionen[i];
                    Status = $"„{spalte.Thema}“, Aufruf {i + 1} von {portionen.Count} - je Aufruf meist 20 Sekunden bis zwei Minuten …";

                    var vorhanden = VorhandeneNamen(spalte, abgewaehlt);
                    var antwort = await FrageKi(KiLuecken.Anfrage(spiel, spalte.Thema, zellen, vorhanden), quelle.Token);

                    verbleibend = antwort.VerbleibendHeute;
                    Nimm(spalte, zellen, antwort, vergleich);
                }

                Status = Entwuerfe.Count == 0
                    ? "Die KI hat keinen brauchbaren Entwurf geliefert."
                    : $"{(Entwuerfe.Count == 1 ? "1 Entwurf" : $"{Entwuerfe.Count} Entwürfe")}. Bitte durchsehen, abwählen, was nicht passt, dann übernehmen.";
            }
            catch (OperationCanceledException)
            {
                Status = Entwuerfe.Count == 0 ? "Abgebrochen." : "Abgebrochen. Was schon da ist, lässt sich übernehmen.";
            }
            catch (Exception e) when (e is ApiException or ServerUnreachableException)
            {
                Status = e.Message + (Entwuerfe.Count == 0 ? string.Empty : " Was schon da ist, lässt sich übernehmen.");
            }
            finally
            {
                abbruch = null;
                Arbeitet = false;
                OnPropertyChanged(nameof(Aufwand));
            }
        }

        /// <summary>Die neuesten zuerst - in die Anfrage passt nur ein Teil.</summary>
        private IEnumerable<string> VorhandeneNamen(Lueckenspalte spalte, IEnumerable<Entwurfszeile> abgewaehlt)
            => abgewaehlt.Concat(Entwuerfe).Where(e => e.Spalte.X == spalte.X).Select(e => e.Belegung.Frage.Designation)
                .Concat(bestand!.Fragen.Where(f => f.CategoryId == spalte.KategorieId).Select(f => f.Designation));

        /// <summary>Übersetzt die Entwürfe in Fragen, lässt Doppelte weg und verteilt sie auf die Zellen der Portion.</summary>
        private void Nimm(
            Lueckenspalte spalte, IReadOnlyCollection<GameGridCoordinate> zellen, KiEntwurfAntwort antwort, List<FragenAehnlichkeit.Kandidat> vergleich)
        {
            var neu = new Dictionary<QuestionBase, KiFrageEntwurf>();

            foreach (var hinweis in antwort.Hinweise)
                Hinweise.Add($"{spalte.Thema}: {hinweis}");

            foreach (var entwurf in antwort.Entwuerfe)
            {
                var (frage, hinweise) = KiEntwurfUebersetzer.Baue(entwurf, spalte.KategorieId ?? Guid.Empty, _ => null, DateTime.Today);

                foreach (var hinweis in hinweise)
                    Hinweise.Add($"{spalte.Thema}: {hinweis}");

                if (frage == null)
                    continue;

                if (FragenAehnlichkeit.Finde(frage.QuestionText, vergleich, Guid.Empty, 1) is [var (gleiche, _), ..])
                {
                    Hinweise.Add($"{spalte.Thema}: „{frage.Designation}“ weggelassen, sie ähnelt „{gleiche.Bezeichnung}“.");
                    continue;
                }

                neu[frage] = entwurf;
                vergleich.Add(Kandidat(frage));
            }

            foreach (var belegung in KiLuecken.Ordne(zellen, neu.Keys))
                Entwuerfe.Add(new Entwurfszeile(spalte, belegung, neu[belegung.Frage]));
        }

        private static FragenAehnlichkeit.Kandidat Kandidat(QuestionBase frage) => new(frage.Id, frage.QuestionText, frage.Designation);

        // ---- Uebernehmen, Abbrechen ----

        public ICommand AcceptCommand => field ??= new AsyncRelayCommand(_ => AcceptAsync(), _ => !Arbeitet && Entwuerfe.Any(e => e.Gewaehlt));

        internal async Task AcceptAsync()
        {
            if (fenster.Spiel is not { } spiel)
                return;

            var gewaehlt = Entwuerfe.Where(e => e.Gewaehlt).Select(e => (e.Spalte, e.Belegung)).ToList();

            await fenster.RunLockedAsync(() => Spielanlage.StoreDraftsAsync(spiel, gewaehlt));
            await fenster.RefreshCellsAsync();

            Entwuerfe.Clear();
            Window?.Close();
        }

        /// <summary>Während einer Anfrage bricht der Knopf sie ab, sonst schließt er.</summary>
        public ICommand CancelCommand => field ??= new RelayCommand(_ =>
        {
            if (abbruch != null)
                abbruch.Cancel();
            else
                Window?.Close();
        });

        /// <summary>Über das Fensterkreuz verlassen: die laufende Anfrage soll nicht weiterzählen.</summary>
        protected override Task OnClosed()
        {
            abbruch?.Cancel();
            return base.OnClosed();
        }
    }
}
