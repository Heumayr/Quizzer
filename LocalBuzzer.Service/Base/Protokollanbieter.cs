using Microsoft.Extensions.Logging;
using Quizzer.DataModels;

namespace LocalBuzzer.Service.Base
{
    /// <summary>
    /// Schreibt Warnungen und Fehler des Buzzer-Servers ins <see cref="Fehlerprotokoll"/> (M82). Ein Fehler im Hub trifft ein
    /// einzelnes Telefon; am PC war davon bisher nichts zu sehen.
    /// </summary>
    public sealed class Protokollanbieter : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Schreiber(categoryName);

        public void Dispose()
        {
        }

        private sealed class Schreiber(string kategorie) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Warning and not LogLevel.None;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel))
                    return;

                var text = $"{kategorie}: {formatter(state, exception)}";
                Fehlerprotokoll.Schreibe("Buzzer-Server", exception == null ? text : text + Environment.NewLine + exception);
            }
        }
    }
}
