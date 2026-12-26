using Quizzer.Client;
using Quizzer.DataModels;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Ki;

namespace Quizzer.Server
{
    /// <summary>
    /// Der eine Weg der Oberfläche zur KI (M71): Claude Code auf diesem Rechner, wenn es eingeschaltet ist, sonst die KI,
    /// die der Admin am Server eingerichtet hat. Claude Code geht damit auch ohne Server und offline vom Server.
    /// </summary>
    public static class KiZugang
    {
        private static readonly Lock Sperre = new();
        private static ClaudeCodeSitzung? sitzung;
        private static (string Programm, string? Modell) sitzungFuer;

        internal const string NichtGefunden = "Claude Code ist auf diesem Rechner nicht zu finden. Installieren und anmelden: Startfenster → KI einrichten.";

        internal const string NichtEingerichtet = "Keine KI eingerichtet. Claude Code auf diesem Rechner: Startfenster → KI einrichten. Am Server richtet sie der Admin ein.";

        public static UserSettings.ClaudeCodeWerte ClaudeCode => UserSettings.Load().ClaudeCode ?? new(false);

        /// <summary>Ob die KI-Knöpfe überhaupt dastehen.</summary>
        public static bool Moeglich => ClaudeCode.Aktiv || (ServerSession.IsActive && !ServerSession.IsOffline);

        public static async Task<KiStatusDto> StatusAsync(CancellationToken ct = default)
        {
            var lokal = ClaudeCode;

            if (lokal.Aktiv)
            {
                var gefunden = ClaudeCodeSuche.Finde(lokal.Programm) != null;
                return new KiStatusDto(gefunden, gefunden ? string.Empty : NichtGefunden, null, true, $"Claude Code auf diesem Rechner: {ModellName(lokal.Modell)}");
            }

            return ServerSession.Api is { } api
                ? await api.GetKiStatusAsync(ct)
                : new KiStatusDto(false, NichtEingerichtet, null, false, string.Empty);
        }

        public static Task<KiEntwurfAntwort> EntwurfAsync(KiEntwurfAnfrage anfrage, CancellationToken ct = default)
        {
            var lokal = ClaudeCode;

            if (lokal.Aktiv)
            {
                return KiAblauf.Pruefe(anfrage) is { } ungueltig
                    ? throw new KiFehler(ungueltig)
                    : KiAblauf.ErzeugeAsync(anfrage, () => Sitzung(lokal), () => new LinkAbruf(), ct);
            }

            return ServerSession.Api is { } api ? api.PostKiEntwurfAsync(anfrage, ct) : throw new KiFehler(NichtEingerichtet);
        }

        /// <summary>Ob Claude Code antwortet - über dieselbe Sitzung wie die Entwürfe. <c>null</c>: ja, sonst der Grund.</summary>
        internal static async Task<string?> ProbeClaudeCodeAsync(CancellationToken ct = default)
        {
            try
            {
                return await KiAblauf.ProbeAsync(Sitzung(ClaudeCode), ct);
            }
            catch (KiFehler e)
            {
                return e.Message;
            }
        }

        /// <summary>Fehler, deren Text für den Nutzer gemacht ist - alles andere ist ein Programmfehler.</summary>
        public static bool IstMeldung(Exception e) => e is ApiException or ServerUnreachableException or KiFehler;

        /// <summary>„ · heute noch 5 Aufrufe" - leer ohne Tageslimit.</summary>
        internal static string Rest(int? verbleibend) => verbleibend is { } n ? $" · heute noch {n} Aufrufe" : string.Empty;

        internal static string ModellName(string? modell) => string.IsNullOrWhiteSpace(modell) ? "Standardmodell" : modell.Trim();

        /// <summary>Eine Sitzung je Programm und Modell - ein anderes Modell gilt damit ab der nächsten Anfrage.</summary>
        private static ClaudeCodeSitzung Sitzung(UserSettings.ClaudeCodeWerte werte)
        {
            var programm = ClaudeCodeSuche.Finde(werte.Programm) ?? throw new KiFehler(NichtGefunden);

            lock (Sperre)
            {
                if (sitzung == null || sitzungFuer != (programm, werte.Modell))
                {
                    sitzung?.Dispose();
                    sitzung = new ClaudeCodeSitzung(programm, werte.Modell);
                    sitzungFuer = (programm, werte.Modell);
                }

                return sitzung;
            }
        }

        /// <summary>Beim Beenden, beim Ausschalten und nach einer neuen Anmeldung: das Claude Code im Hintergrund schließen.</summary>
        public static void Shutdown()
        {
            lock (Sperre)
            {
                sitzung?.Dispose();
                sitzung = null;
            }
        }
    }
}
