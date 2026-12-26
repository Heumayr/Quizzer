using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Logic.Ki;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Server
{
    /// <summary>
    /// Der obere Teil von „KI einrichten" (M71): Claude Code auf diesem Rechner - an oder aus, Modell, Pfad, Anmeldung.
    /// Jede Änderung gilt sofort; sie gehört diesem Windows-Nutzer, nicht dem Server.
    /// </summary>
    public sealed class ClaudeCodeEinstellungen : UcViewModelBase
    {
        private UserSettings.ClaudeCodeWerte werte = KiZugang.ClaudeCode;

        public sealed record ModellWahl(string Wert, string Name);

        /// <summary>Kurznamen, die Claude Code selbst auf das jeweils neueste Modell auflöst. Volle Namen nimmt das Feld daneben.</summary>
        public ModellWahl[] Modelle { get; } =
        [
            new(string.Empty, "Standard von Claude Code"),
            new("opus", "Opus"),
            new("sonnet", "Sonnet"),
            new("haiku", "Haiku"),
            new("fable", "Fable"),
        ];

        public bool Aktiv
        {
            get => werte.Aktiv;
            set => Merke(werte with { Aktiv = value });
        }

        public Visibility AktivVisibility => Aktiv ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Leer heißt: das Modell, das in Claude Code eingestellt ist.</summary>
        public string Modell
        {
            get => werte.Modell ?? string.Empty;
            set => Merke(werte with { Modell = string.IsNullOrWhiteSpace(value) ? null : value.Trim() });
        }

        public string Programm
        {
            get => werte.Programm ?? string.Empty;
            set => Merke(werte with { Programm = string.IsNullOrWhiteSpace(value) ? null : value.Trim() });
        }

        public string Stand => ClaudeCodeSuche.Finde(werte.Programm) is { } gefunden
            ? $"Gefunden: {gefunden}"
            : "Claude Code ist nicht zu finden. In der PowerShell installieren: irm https://claude.ai/install.ps1 | iex";

        public string Message { get => field; private set { field = value; OnPropertyChanged(); } } = string.Empty;

        private void Merke(UserSettings.ClaudeCodeWerte neu)
        {
            if (neu == werte)
                return;

            werte = neu;
            UserSettings.SaveClaudeCode(neu);

            if (!neu.Aktiv)
                KiZugang.Shutdown();

            Message = string.Empty;
            OnPropertyChanged(nameof(Aktiv));
            OnPropertyChanged(nameof(AktivVisibility));
            OnPropertyChanged(nameof(Modell));
            OnPropertyChanged(nameof(Programm));
            OnPropertyChanged(nameof(Stand));
        }

        /// <summary>Das einzige Mal, dass ein Terminal sichtbar wird: die Anmeldung braucht den Nutzer.</summary>
        public ICommand AnmeldenCommand => field ??= new RelayCommand(_ =>
        {
            OnPropertyChanged(nameof(Stand));

            if (ClaudeCodeSuche.Finde(werte.Programm) is not { } programm)
            {
                Message = Stand;
                return;
            }

            // Die laufende Sitzung kennt noch die alte Anmeldung.
            KiZugang.Shutdown();

            try
            {
                using var terminal = Process.Start(new ProcessStartInfo(programm) { UseShellExecute = true, ArgumentList = { "auth", "login" } });
                Message = "Das Terminal öffnet den Browser. Dort mit dem Claude-Konto anmelden, danach hier testen.";
            }
            catch (Win32Exception e)
            {
                Message = $"Claude Code ließ sich nicht starten: {e.Message}";
            }
        });

        public ICommand ProbeCommand => field ??= new AsyncRelayCommand(async _ =>
        {
            OnPropertyChanged(nameof(Stand));
            Message = "Claude Code startet und schreibt einen Probeentwurf …";
            Message = await KiZugang.ProbeClaudeCodeAsync() ?? $"Claude Code antwortet ({KiZugang.ModellName(werte.Modell)}).";
        });
    }
}
