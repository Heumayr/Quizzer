using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Katalog;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Quizzer.Views.Fragenkatalog
{
    /// <summary>
    /// Kategorien zusammenführen und leere entfernen, aus der Kategorienliste heraus. Gerechnet und geschrieben wird in
    /// <see cref="KategorienPflege"/>.
    /// </summary>
    public sealed class KategorienPflegeViewModel : UcViewModelBase
    {
        private const string Titel = "Kategorien zusammenführen";
        private const string TitelLeere = "Leere Kategorien entfernen";

        private readonly Func<IEnumerable<Category>> alle;
        private readonly Func<Task> sichern;
        private readonly Func<Task> neuLaden;
        private Category? ziel;

        /// <param name="alle">Die Zeilen der Liste.</param>
        /// <param name="sichern">Schreibt, was in der Liste getippt wurde - das Neuladen danach verwürfe es.</param>
        /// <param name="neuLaden">Liest die Liste neu.</param>
        public KategorienPflegeViewModel(Func<IEnumerable<Category>> alle, Func<Task> sichern, Func<Task> neuLaden)
        {
            this.alle = alle;
            this.sichern = sichern;
            this.neuLaden = neuLaden;
            Ausgewaehlte.CollectionChanged += (_, _) => AuswahlGeaendert();
        }

        /// <summary>
        /// Die ausgewählten Zeilen des Rasters. <c>object</c>, weil auch die leere Eingabezeile darunter sein kann.
        /// </summary>
        public ObservableCollection<object> Ausgewaehlte { get; } = new();

        public IReadOnlyList<Category> Ziele { get; private set; } = [];

        /// <summary>Welche Kategorie bleibt - vorgeschlagen ist die mit den meisten Fragen.</summary>
        public Category? Ziel
        {
            get => ziel;
            set
            {
                // null schreibt die ComboBox beim Austausch ihrer Liste.
                if (value == null || ziel == value)
                    return;

                ziel = value;
                OnPropertyChanged();
            }
        }

        public bool KannZusammenfuehren => Ziele.Count > 1;

        public string Anleitung => KannZusammenfuehren
            ? $"{Ziele.Count} Kategorien ausgewählt. Diese bleibt und bekommt alle Fragen:"
            : "Wählen Sie mit gedrückter Strg-Taste mindestens zwei Zeilen aus.";

        private AsyncRelayCommand? zusammenfuehrenCommand;
        public ICommand ZusammenfuehrenCommand => zusammenfuehrenCommand
            ??= new AsyncRelayCommand(_ => ZusammenfuehrenAsync(), _ => KannZusammenfuehren);

        private AsyncRelayCommand? leereEntfernenCommand;
        public ICommand LeereEntfernenCommand => leereEntfernenCommand ??= new AsyncRelayCommand(_ => LeereEntfernenAsync());

        private void AuswahlGeaendert()
        {
            Ziele = GewaehlteKategorien();
            ziel = Ziele.MaxBy(k => k.Fragenzahl);

            OnPropertyChanged(nameof(Ziele));
            OnPropertyChanged(nameof(Ziel));
            OnPropertyChanged(nameof(KannZusammenfuehren));
            OnPropertyChanged(nameof(Anleitung));
        }

        private List<Category> GewaehlteKategorien()
            => Ausgewaehlte.OfType<Category>().Where(k => !string.IsNullOrWhiteSpace(k.Designation)).ToList();

        private async Task ZusammenfuehrenAsync()
        {
            if (!KannZusammenfuehren || Ziel is not { } bleibt)
                return;

            var quellen = Ziele.Where(k => k != bleibt).ToList();
            var mitglied = Schreibrecht.Mitglied;
            var namen = string.Join(", ", quellen.Select(k => $"„{k.Designation}“ ({Fragen(k.Fragenzahl)})"));

            var danach = mitglied == null
                ? (quellen.Count == 1 ? "Die alte Kategorie wird danach entfernt." : "Die alten Kategorien werden danach entfernt.")
                  + " Das lässt sich nicht rückgängig machen."
                : "Es wandern nur Ihre eigenen Fragen und die ohne Besitzer. Entfernen kann Kategorien am Server nur der Admin, die alten bleiben also stehen.";

            if (!UserPrompt.Confirm($"Alle Fragen aus {namen} nach „{bleibt.Designation}“ legen?"
                    + Environment.NewLine + Environment.NewLine + danach, Titel))
                return;

            await sichern();
            var ergebnis = await KategorienPflege.MergeAsync(bleibt.Id, quellen.Select(k => k.Id).ToList(), mitglied);
            await neuLaden();

            if (ergebnis.Geblieben > 0)
                UserPrompt.Inform($"{Fragen(ergebnis.Verschoben)} verschoben. {Fragen(ergebnis.Geblieben)} anderer Spielleiter blieben, wo sie sind.", Titel);
        }

        private async Task LeereEntfernenAsync()
        {
            if (Schreibrecht.Mitglied != null)
            {
                UserPrompt.Inform("Im Servermodus kann nur der Admin Kategorien entfernen, und nur mit Verbindung zum Server.", TitelLeere);
                return;
            }

            var gewaehlt = GewaehlteKategorien();
            var leere = (gewaehlt.Count > 0 ? gewaehlt : alle())
                .Where(k => k.Id != Guid.Empty && k.Fragenzahl == 0 && !string.IsNullOrWhiteSpace(k.Designation))
                .ToList();

            if (leere.Count == 0)
            {
                UserPrompt.Inform(gewaehlt.Count > 0
                    ? "In den ausgewählten Kategorien liegen noch Fragen. Entfernt wird nur, was leer ist."
                    : "Es gibt keine leere Kategorie.", TitelLeere);
                return;
            }

            if (!UserPrompt.Confirm($"Diese Kategorien ohne Fragen entfernen?" + Environment.NewLine + Environment.NewLine
                    + string.Join(Environment.NewLine, leere.Select(k => k.Designation)), TitelLeere))
                return;

            await sichern();
            await KategorienPflege.DeleteEmptyAsync(leere.Select(k => k.Id).ToList());
            await neuLaden();
        }

        private static string Fragen(int anzahl) => anzahl == 1 ? "1 Frage" : $"{anzahl} Fragen";
    }
}
