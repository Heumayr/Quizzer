using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Spielaufbau;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Der Assistent für ein neues Spiel (M51, Nummer 9): Name, Zeilen und Kategorien wählen, das Feld füllt sich aus dem
    /// Fragenbestand - nie gespielte zuerst. Danach geht der Spielaufbau auf, dort lässt sich alles ändern.
    /// </summary>
    public sealed class NewGameWizardViewModel : ViewModelBase
    {
        /// <summary>Eine Kategorie zum Ankreuzen.</summary>
        public sealed class Kategoriewahl(Category kategorie, int neu, int gesamt, Action<Kategoriewahl> umgeschaltet) : UcViewModelBase
        {
            public Category Kategorie { get; } = kategorie;

            /// <summary>Fragen, die noch nie gespielt sind und auf keinem anderen Spielfeld liegen.</summary>
            public int Neu { get; } = neu;

            public string Name => Kategorie.Designation;

            public string Bestand => $"{Neu} neu von {gesamt}";

            /// <summary>Die Spalte ab 1; 0: nicht gewählt.</summary>
            public int Spalte
            {
                get => field;
                internal set
                {
                    field = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(Gewaehlt));
                    OnPropertyChanged(nameof(SpalteText));
                }
            }

            public string SpalteText => Spalte == 0 ? string.Empty : $"Spalte {Spalte}";

            public bool Gewaehlt
            {
                get => Spalte > 0;
                set
                {
                    if (value != Gewaehlt)
                        umgeschaltet(this);
                }
            }
        }

        private const int Vorgabe = 5;

        private readonly List<Kategoriewahl> reihenfolge = [];
        private Fragenbestand? bestand;

        public ObservableCollection<Kategoriewahl> Kategorien { get; } = new();

        /// <summary>Das angelegte Spiel; <c>null</c> nach „Abbrechen".</summary>
        public Game? Angelegt { get; private set; }

        public string Name { get => field; set { field = value; Rechne(); } } = "Neues Spiel";

        public int Zeilen { get => field; set { field = value; OnPropertyChanged(); Rechne(); } } = Vorgabe;

        /// <summary>So viele Kategorien schlägt der Knopf vor.</summary>
        public int Anzahl { get => field; set { field = value; OnPropertyChanged(); } } = Vorgabe;

        /// <summary>„5 Spalten × 5 Zeilen: 23 von 25 Zellen belegt" - oder was noch fehlt.</summary>
        public string Vorschau { get => field; private set { field = value; OnPropertyChanged(); } } = string.Empty;

        public IReadOnlyList<string> Hinweise { get => field; private set { field = value; OnPropertyChanged(); } } = [];

        private Spielauftrag Auftrag => new(Name, Zeilen, reihenfolge.Select(k => k.Kategorie).ToList());

        protected override Task OnloadAsync() => LoadAsync();

        internal async Task LoadAsync()
        {
            bestand = await Spielanlage.LoadStockAsync();
            var nachKategorie = bestand.Fragen.ToLookup(f => f.CategoryId);

            Kategorien.Clear();
            foreach (var kategorie in bestand.Kategorien.OrderBy(k => k.Designation, StringComparer.CurrentCultureIgnoreCase))
            {
                var fragen = nachKategorie[kategorie.Id].Where(f => !f.KiUngeprueft).ToList();

                if (fragen.Count > 0)
                    Kategorien.Add(new Kategoriewahl(kategorie, fragen.Count(IstNeu), fragen.Count, SchalteUm));
            }

            Rechne();
        }

        private bool IstNeu(DataModels.Models.QuestionBase frage) => frage.Statistik.Gespielt == 0 && !bestand!.Verplant.Contains(frage.Id);

        /// <summary>Die Reihenfolge des Ankreuzens ist die der Spalten; fällt eine weg, rücken die übrigen nach.</summary>
        private void SchalteUm(Kategoriewahl wahl)
        {
            if (!reihenfolge.Remove(wahl))
                reihenfolge.Add(wahl);

            wahl.Spalte = 0;
            Nummeriere();
        }

        private void Nummeriere()
        {
            for (var i = 0; i < reihenfolge.Count; i++)
                reihenfolge[i].Spalte = i + 1;

            Rechne();
        }

        public ICommand SuggestCommand => field ??= new RelayCommand(_ => Suggest(), _ => Kategorien.Count > 0);

        /// <summary>Nimmt die Kategorien mit den meisten neuen Fragen. Was über die Zeilenzahl hinausgeht, zählt nicht - der Zufall mischt Gleichstände.</summary>
        internal void Suggest()
        {
            foreach (var wahl in reihenfolge)
                wahl.Spalte = 0;

            reihenfolge.Clear();
            reihenfolge.AddRange(Kategorien
                .OrderByDescending(k => Math.Min(k.Neu, Zeilen))
                .ThenBy(_ => Random.Shared.Next())
                .Take(Math.Clamp(Anzahl, 1, Rastergrenzen.MaxZeilenSpalten)));
            Nummeriere();
        }

        private void Rechne()
        {
            if (bestand == null)
                return;

            if (Kategorien.Count == 0)
            {
                (Vorschau, Hinweise) = ("Es gibt noch keine Fragen, aus denen sich ein Spiel füllen ließe.", []);
                return;
            }

            if (Spielentwurf.Problem(Auftrag) is { } problem)
            {
                (Vorschau, Hinweise) = (problem, []);
                return;
            }

            var ergebnis = Spielentwurf.Baue(Auftrag, bestand);
            var zellen = ergebnis.Spiel.GameGridCoordinates.Count;
            Vorschau = $"{ergebnis.Spiel.Width} × {ergebnis.Spiel.Height}: {ergebnis.Belegt} von {zellen} Zellen belegt.";
            Hinweise = ergebnis.Hinweise;
        }

        public ICommand CreateCommand => field ??= new AsyncRelayCommand(
            _ => CreateAsync(), _ => bestand != null && Spielentwurf.Problem(Auftrag) == null);

        internal async Task CreateAsync()
        {
            var spiel = Spielentwurf.Baue(Auftrag, bestand!).Spiel;

            // Wie bei „Neues Spiel": wer es anlegt, leitet es.
            spiel.ModeratorPlayerId = Session.CurrentModeratorId;

            await Spielanlage.InsertAsync(spiel);
            Angelegt = spiel;
            Window?.Close();
        }

        public ICommand CancelCommand => field ??= new RelayCommand(_ => Window?.Close());

        public override Task VMSaveAsync() => Task.CompletedTask;
    }
}
