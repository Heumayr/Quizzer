using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Diagnostics;

namespace Quizzer.LogicUnitTests.Shared
{
    /// <summary>
    /// Schreibt mit, welche SQL-Befehle EF absetzt, solange das Objekt lebt - für Zusicherungen über die Zahl der
    /// Abfragen statt über Zeitgrenzen, die auf jedem Rechner anders ausfallen. <b>Den Controller erst danach anlegen:</b>
    /// ein Kontext, der schon ohne Zuhörer gearbeitet hat, meldet seine Befehle eine Weile nicht.
    /// </summary>
    internal sealed class SqlMitschrift : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly List<IDisposable> subscriptions = [];
        private readonly List<string> commands = [];

        public SqlMitschrift() => subscriptions.Add(DiagnosticListener.AllListeners.Subscribe(this));

        /// <summary>Die Befehle, die aus der genannten Tabelle lesen.</summary>
        public List<string> Reads(string table)
        {
            lock (commands)
                return commands.Where(c => c.StartsWith("SELECT", StringComparison.Ordinal) && c.Contains($"[{table}]")).ToList();
        }

        /// <summary>Alle Befehle seit Beginn.</summary>
        public int Count
        {
            get
            {
                lock (commands)
                    return commands.Count;
            }
        }

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == DbLoggerCategory.Name)
                subscriptions.Add(value.Subscribe(this));
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Key != RelationalEventId.CommandExecuting.Name || value.Value is not CommandEventData data)
                return;

            lock (commands)
                commands.Add(data.Command.CommandText.TrimStart());
        }

        public void OnCompleted() { }

        public void OnError(Exception error) { }

        public void Dispose() => subscriptions.ForEach(s => s.Dispose());
    }
}
