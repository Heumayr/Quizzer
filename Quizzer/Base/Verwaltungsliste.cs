using Quizzer.DataModels.Models;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Data;

namespace Quizzer.Base
{
    /// <summary>
    /// Die Liste eines Verwaltungsfensters, die ein Neuladen übersteht (M75, FP3): Sortierung und Auswahl bleiben, weil
    /// Sammlung und Ansicht dieselben bleiben und nur der Inhalt wechselt.
    /// </summary>
    /// <param name="sortierung">Wonach die Liste sortiert ist, bis jemand auf einen Spaltenkopf klickt.</param>
    public sealed class Verwaltungsliste<T>(string sortierung) where T : ModelBase
    {
        private readonly Quelle quelle = [];
        private readonly Quelle auswahl = [];

        private ICollectionView? ansicht;

        public ObservableCollection<T> Eintraege => quelle;

        /// <summary>Entsteht erst mit dem Fenster: eine Ansicht gehört dem Thread, auf dem sie angelegt wird.</summary>
        public ICollectionView Ansicht => ansicht ??= NeueAnsicht();

        /// <summary>Die ausgewählten Zeilen, in beide Richtungen gekoppelt über <see cref="DataGridSelectedItemsBehavior"/>.</summary>
        public ObservableCollection<T> Auswahl => auswahl;

        /// <summary>Tauscht den Inhalt. Wieder ausgewählt wird nur, was noch da und nicht ausgefiltert ist.</summary>
        public void Zeige(IEnumerable<T> eintraege)
        {
            var gewaehlt = Auswahl.Select(e => e.Id).ToHashSet();

            quelle.Ersetze(eintraege);
            auswahl.Ersetze(quelle.Where(e => gewaehlt.Contains(e.Id) && (ansicht?.Contains(e) ?? true)));
        }

        private ICollectionView NeueAnsicht()
        {
            var neu = CollectionViewSource.GetDefaultView(quelle);
            neu.SortDescriptions.Add(new SortDescription(sortierung, ListSortDirection.Ascending));
            return neu;
        }

        /// <summary>Meldet einen Austausch einmal statt je Zeile - sonst sortierte die Ansicht bei jeder neu ein.</summary>
        private sealed class Quelle : ObservableCollection<T>
        {
            public void Ersetze(IEnumerable<T> eintraege)
            {
                var neu = eintraege.ToList();

                Items.Clear();
                foreach (var eintrag in neu)
                    Items.Add(eintrag);

                OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
                OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
                OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            }
        }
    }
}
