using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Logic.Sicherung;
using Quizzer.Server;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.Sicherung
{
    /// <summary>Eine Zeile der Auswahl.</summary>
    public sealed record Sicherungszeile(Sicherungsdatei Datei, string Text);

    /// <summary>Die Karte „Sicherung" in den Einstellungen (M82): anlegen, zurückholen, Ordner öffnen.</summary>
    public sealed class SicherungViewModel : UcViewModelBase
    {
        private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

        public SicherungViewModel() => Laden();

        /// <summary>Im Servermodus liegt der Bestand am Server; hier gibt es nur eine Zwischendatenbank.</summary>
        internal static bool GehtHier => !ServerSession.IsConfigured && Sicherungswerk.Aktuell.IstMoeglich();

        public Visibility BedienungVisibility => GehtHier ? Visibility.Visible : Visibility.Collapsed;

        public string Hinweis => ServerSession.IsConfigured
            ? "Mit Konto am Quizzer-Server liegen Spiele und Fragen am Server und werden dort gesichert."
            : GehtHier
                ? "Einmal am Tag und vor jedem Umbau der Datenbank legt Quizzer von selbst eine Sicherung an. Darin sind Spiele, Fragen, Spieler und Punkte. "
                    + "Bilder, Töne und Videos liegen im Datenordner und sind nicht dabei."
                : "Gesichert wird nur die lokale Datenbank (LocalDB). Einen anderen SQL Server sicherst du mit seinen eigenen Werkzeugen.";

        public IReadOnlyList<Sicherungszeile> Zeilen { get; private set => Setze(ref field, value); } = [];

        public Sicherungszeile? Ausgewaehlt { get; set => Setze(ref field, value); }

        /// <summary>Was gerade geschieht oder zuletzt geschah.</summary>
        public string Stand { get; private set => Setze(ref field, value); } = string.Empty;

        public AsyncRelayCommand SichernCommand => field ??= new AsyncRelayCommand(async _ =>
        {
            Stand = "Sicherung läuft …";

            try
            {
                await Task.Run(() => Sicherungswerk.Aktuell.Anlegen(Sicherungsanlass.VonHand));
            }
            catch (Exception ex)
            {
                Fehlerprotokoll.Schreibe("Sicherung", ex);
                Stand = "Das ging nicht: " + ex.Message;
                return;
            }

            Laden();
        });

        public AsyncRelayCommand ZurueckholenCommand => field ??= new AsyncRelayCommand(
            _ => ZurueckholenAsync(Ausgewaehlt!.Datei),
            _ => Ausgewaehlt != null);

        public ICommand OrdnerCommand => field ??= new RelayCommand(_ =>
        {
            Directory.CreateDirectory(Sicherungsablage.Ordner);
            SettingsViewModel.OrdnerOeffner(Sicherungsablage.Ordner);
        });

        private void Laden()
        {
            Zeilen = GehtHier ? [.. Sicherungswerk.Aktuell.Vorhandene().Select(d => new Sicherungszeile(d, Beschreibe(d)))] : [];
            Ausgewaehlt = Zeilen.FirstOrDefault();
            Stand = Zeilen.Count == 0 ? "Es gibt noch keine Sicherung." : $"Zuletzt gesichert: {Zeit(Zeilen[0].Datei)}";
        }

        private async Task ZurueckholenAsync(Sicherungsdatei datei)
        {
            if (!UserPrompt.Confirm(
                    $"Spiele, Fragen, Spieler und Punkte werden durch den Stand vom {Zeit(datei)} ersetzt. Was danach dazukam, ist dann weg."
                    + Environment.NewLine + Environment.NewLine
                    + "Der jetzige Stand wird vorher gesichert. Danach startet das Programm neu."
                    + Environment.NewLine + Environment.NewLine + "Sicherung zurückholen?",
                    "Sicherung zurückholen"))
                return;

            Stand = "Der jetzige Stand wird gesichert …";

            if (!await JetzigenStandSichernAsync())
            {
                Laden();
                return;
            }

            Stand = "Die Sicherung wird zurückgeholt …";

            try
            {
                await Task.Run(() => Sicherungswerk.Aktuell.Zurueckholen(datei));
            }
            catch (Exception ex)
            {
                Fehlerprotokoll.Schreibe("Sicherung", ex);
                Laden();
                UserPrompt.Inform("Die Sicherung ließ sich nicht zurückholen, der jetzige Stand bleibt:" + Environment.NewLine + Environment.NewLine + ex.Message, "Sicherung zurückholen");
                return;
            }

            AppRestart.Restart();
        }

        /// <summary>Eine beschädigte Datenbank lässt sich nicht mehr sichern - gerade dann soll das Zurückholen noch gehen.</summary>
        private static async Task<bool> JetzigenStandSichernAsync()
        {
            try
            {
                await Task.Run(() => Sicherungswerk.Aktuell.Anlegen(Sicherungsanlass.VorZurueckholen));
                return true;
            }
            catch (Exception ex)
            {
                Fehlerprotokoll.Schreibe("Sicherung", ex);

                return UserPrompt.Confirm(
                    "Der jetzige Stand ließ sich nicht sichern:" + Environment.NewLine + Environment.NewLine + ex.Message
                    + Environment.NewLine + Environment.NewLine + "Trotzdem zurückholen? Der jetzige Stand ist dann verloren.",
                    "Sicherung zurückholen");
            }
        }

        private static string Zeit(Sicherungsdatei datei) => datei.Zeitpunkt.ToString("d. MMMM yyyy, HH:mm", Deutsch) + " Uhr";

        private static string Beschreibe(Sicherungsdatei datei)
        {
            var anlass = datei.Anlass switch
            {
                Sicherungsanlass.Taeglich => "automatisch",
                Sicherungsanlass.VorAktualisierung => "vor einem Umbau der Datenbank",
                Sicherungsanlass.VorZurueckholen => "vor einem Zurückholen",
                _ => "von Hand",
            };

            return $"{Zeit(datei)} – {anlass}, {(datei.Bytes / 1048576.0).ToString("0.0", Deutsch)} MB";
        }

        private void Setze<T>(ref T feld, T wert, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            feld = wert;
            OnPropertyChanged(name);
        }
    }
}
