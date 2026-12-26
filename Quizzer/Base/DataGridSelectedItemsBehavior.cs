using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows;

namespace Quizzer.Base
{
    public static class DataGridSelectedItemsBehavior
    {
        public static readonly DependencyProperty SelectedItemsProperty =
            DependencyProperty.RegisterAttached(
                "SelectedItems",
                typeof(IList),
                typeof(DataGridSelectedItemsBehavior),
                new PropertyMetadata(null, OnSelectedItemsChanged));

        public static void SetSelectedItems(DependencyObject element, IList value)
            => element.SetValue(SelectedItemsProperty, value);

        public static IList GetSelectedItems(DependencyObject element)
            => (IList)element.GetValue(SelectedItemsProperty);

        private static void OnSelectedItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DataGrid dataGrid)
            {
                dataGrid.SelectionChanged -= DataGrid_SelectionChanged;
                dataGrid.SelectionChanged += DataGrid_SelectionChanged;

                // Und zurück (M75, FP3): was das ViewModel auswählt, etwa nach einem Neuladen, markiert die Tabelle.
                if (e.NewValue is INotifyCollectionChanged liste)
                    liste.CollectionChanged += (_, _) => UebernimmAuswahl(dataGrid);
            }
        }

        private static readonly DependencyProperty IsSyncingProperty =
            DependencyProperty.RegisterAttached("IsSyncing", typeof(bool), typeof(DataGridSelectedItemsBehavior), new PropertyMetadata(false));

        private static void UebernimmAuswahl(DataGrid dataGrid)
        {
            // Tabellen mit Einzelauswahl kennen SelectedItems nur lesend.
            if ((bool)dataGrid.GetValue(IsSyncingProperty) || dataGrid.SelectionMode == DataGridSelectionMode.Single)
                return;

            dataGrid.SetValue(IsSyncingProperty, true);

            try
            {
                var gewaehlt = GetSelectedItems(dataGrid).Cast<object>().Where(dataGrid.Items.Cast<object>().ToHashSet().Contains).ToList();

                dataGrid.SelectedItems.Clear();
                foreach (var eintrag in gewaehlt)
                    dataGrid.SelectedItems.Add(eintrag);

                if (gewaehlt.Count > 0)
                    dataGrid.ScrollIntoView(gewaehlt[0]);
            }
            finally
            {
                dataGrid.SetValue(IsSyncingProperty, false);
            }
        }

        private static void DataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is DataGrid dataGrid && !(bool)dataGrid.GetValue(IsSyncingProperty))
            {
                var boundList = GetSelectedItems(dataGrid);
                if (boundList == null) return;

                dataGrid.SetValue(IsSyncingProperty, true);

                try
                {
                    boundList.Clear();
                    foreach (var item in dataGrid.SelectedItems)
                        boundList.Add(item);
                }
                finally
                {
                    dataGrid.SetValue(IsSyncingProperty, false);
                }
            }
        }
    }
}