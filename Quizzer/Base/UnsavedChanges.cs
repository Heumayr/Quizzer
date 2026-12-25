using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Quizzer.Base
{
    /// <summary>Eine Maske, deren Änderungen erst „Speichern" festhält.</summary>
    public interface IHasUnsavedChanges
    {
        bool HasUnsavedChanges { get; }

        /// <summary>Was beim Schließen gefragt wird. Ja verwirft, Nein lässt die Maske offen.</summary>
        string DiscardQuestion { get; }
    }

    /// <summary>
    /// Vergleicht den Stand der Maske mit dem zuletzt gespeicherten. Ein Vergleich statt eines „geändert"-Merkers: die
    /// Modelle melden Änderungen nicht, und wer etwas zurücktippt, hat nichts zu verlieren.
    /// </summary>
    public sealed class ChangeTracker(Func<string> snapshot)
    {
        private string? saved;

        /// <summary>Ob seit <see cref="MarkSaved"/> etwas anders wurde. Vorher ist nichts geladen, also auch nichts zu verlieren.</summary>
        public bool HasChanges => saved != null && saved != snapshot();

        public void MarkSaved() => saved = snapshot();
    }

    /// <summary>Fragt beim Schließen eines Fensters nach, wenn ungespeicherte Änderungen verloren gingen.</summary>
    public static class UnsavedChangesGuard
    {
        internal const string Caption = "Ungespeicherte Änderungen";

        /// <summary>Einmal im Konstruktor des Fensters rufen. Gilt für jeden Weg hinaus: Kreuz, Escape, „Abbrechen", Alt+F4.</summary>
        public static void Attach(Window window) => window.Closing += OnClosing;

        private static void OnClosing(object? sender, CancelEventArgs e)
        {
            if (e.Cancel || sender is not Window { DataContext: IHasUnsavedChanges mask } window)
                return;

            FlushFocusedField(window);

            if (mask.HasUnsavedChanges && !UserPrompt.Confirm(mask.DiscardQuestion, Caption))
                e.Cancel = true;
        }

        /// <summary>Escape nimmt dem Feld den Fokus nicht - ohne das wäre das zuletzt Getippte unbemerkt weg.</summary>
        private static void FlushFocusedField(Window window)
        {
            if (FocusManager.GetFocusedElement(window) is TextBox field)
                field.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }
    }
}
