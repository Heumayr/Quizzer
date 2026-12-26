using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.Extentions;
using System.Windows.Input;

namespace Quizzer.Views.Fragenkatalog
{
    /// <summary>Ein Eintrag einer Filterauswahl; der erste heißt „Alle …" und schränkt nicht ein.</summary>
    public sealed record Filterwahl<T>(string Name, T Wert);

    /// <summary>
    /// Suche und Filter über einer Fragenliste (Fragenliste und Auswahl für eine Zelle). Zur Wahl steht nur, was in der Liste
    /// vorkommt. Wer die Liste hält, meldet sie mit <see cref="SetzeFragen"/> und filtert bei <see cref="Geaendert"/> neu.
    /// </summary>
    public sealed class FragenfilterViewModel : UcViewModelBase
    {
        private static readonly Filterwahl<IReadOnlyCollection<Guid>> AlleKategorien = new("Alle Kategorien", []);
        private static readonly Filterwahl<QuestionType?> AlleTypen = new("Alle Typen", null);
        private static readonly Filterwahl<Difficulty?> AlleSchwierigkeiten = new("Jede Schwierigkeit", null);

        private IReadOnlyCollection<QuestionBase> fragen = [];
        private bool still;

        public event Action? Geaendert;

        public Fragenfilter Filter { get; private set; } = new();

        public IReadOnlyList<Filterwahl<IReadOnlyCollection<Guid>>> Kategorien { get; private set; } = [AlleKategorien];

        public IReadOnlyList<Filterwahl<QuestionType?>> Typen { get; private set; } = [AlleTypen];

        public IReadOnlyList<Filterwahl<Difficulty?>> Schwierigkeiten { get; private set; } = [AlleSchwierigkeiten];

        public string Text
        {
            get => Filter.Text;
            set => Setze(Filter with { Text = value ?? string.Empty });
        }

        /// <summary><c>null</c> kommt beim Austausch der Liste aus der ComboBox und heißt nicht „alle".</summary>
        public Filterwahl<IReadOnlyCollection<Guid>>? Kategorie
        {
            get => Kategorien.FirstOrDefault(k => ReferenceEquals(k.Wert, Filter.Kategorien)) ?? Kategorien[0];
            set => Setze(value == null ? Filter : Filter with { Kategorien = value.Wert });
        }

        public Filterwahl<QuestionType?>? Typ
        {
            get => Typen.FirstOrDefault(t => t.Wert == Filter.Typ) ?? Typen[0];
            set => Setze(value == null ? Filter : Filter with { Typ = value.Wert });
        }

        public Filterwahl<Difficulty?>? Schwierigkeit
        {
            get => Schwierigkeiten.FirstOrDefault(s => s.Wert == Filter.Schwierigkeit) ?? Schwierigkeiten[0];
            set => Setze(value == null ? Filter : Filter with { Schwierigkeit = value.Wert });
        }

        public bool NurNieGespielte
        {
            get => Filter.NurNieGespielte;
            set => Setze(Filter with { NurNieGespielte = value });
        }

        /// <summary>M32: nur KI-Entwürfe, deren Fakten noch niemand bestätigt hat.</summary>
        public bool NurUngepruefte
        {
            get => Filter.NurUngepruefte;
            set => Setze(Filter with { NurUngepruefte = value });
        }

        public string UngeprueftText => $"Nur ungeprüfte KI-Entwürfe ({fragen.Count(q => q.KiUngeprueft)})";

        /// <summary>„12 von 80 Fragen" - damit eine kurze Liste nicht wie der ganze Bestand aussieht.</summary>
        public string Treffertext
        {
            get
            {
                var treffer = fragen.Count(Filter.Passt);

                return treffer < fragen.Count ? $"{treffer} von {fragen.Count} Fragen" : treffer == 1 ? "1 Frage" : $"{treffer} Fragen";
            }
        }

        private RelayCommand? zuruecksetzenCommand;

        public ICommand ZuruecksetzenCommand => zuruecksetzenCommand ??= new RelayCommand(_ => Setze(new Fragenfilter { Kategorien = AlleKategorien.Wert }));

        /// <summary>
        /// Neue Liste, etwa nach dem Bearbeiten einer Frage. Der Filter bleibt; was es in der Liste nicht mehr gibt, fällt
        /// auf „Alle" zurück - sonst bliebe sie leer, ohne dass jemand sieht, warum.
        /// </summary>
        public void SetzeFragen(IEnumerable<QuestionBase> neue)
        {
            var kategorie = Kategorie?.Name;

            fragen = neue.ToList();

            Kategorien = [AlleKategorien, .. fragen
                .Where(q => !string.IsNullOrWhiteSpace(q.Category?.Designation))
                .GroupBy(q => q.Category!.Designation.Trim(), StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(g => new Filterwahl<IReadOnlyCollection<Guid>>(g.Key, g.Select(q => q.CategoryId).ToHashSet()))];

            Typen = [AlleTypen, .. fragen
                .GroupBy(q => q.Typ)
                .Select(g => new Filterwahl<QuestionType?>(g.First().TypDisplayName, g.Key))
                .OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];

            Schwierigkeiten = [AlleSchwierigkeiten, .. fragen
                .Select(q => q.Difficulty).Distinct().Order()
                .Select(d => new Filterwahl<Difficulty?>(d.DescriptionOrString(), d))];

            var gewaehlt = Kategorien.FirstOrDefault(k => string.Equals(k.Name, kategorie, StringComparison.CurrentCultureIgnoreCase)) ?? AlleKategorien;

            Filter = Filter with { Kategorien = gewaehlt.Wert, Typ = Typ!.Wert, Schwierigkeit = Schwierigkeit!.Wert };
            Melde();
        }

        /// <summary>Wählt die Kategorie vor, wenn es in der Liste Fragen dazu gibt; sonst bleibt der Filter.</summary>
        public void WaehleKategorie(Guid id)
        {
            if (Kategorien.FirstOrDefault(k => k.Wert.Contains(id)) is { } wahl)
                Kategorie = wahl;
        }

        private void Setze(Fragenfilter neu)
        {
            // Beim Melden schreiben die ComboBoxen ihre Auswahl zurück - das ist keine neue Wahl.
            if (still || neu == Filter)
                return;

            Filter = neu;
            Melde();
        }

        private void Melde()
        {
            still = true;

            try
            {
                OnPropertyChanged(string.Empty);
            }
            finally
            {
                still = false;
            }

            Geaendert?.Invoke();
        }
    }
}
