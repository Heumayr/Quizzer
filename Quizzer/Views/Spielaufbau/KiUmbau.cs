using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Spielaufbau;
using Quizzer.Server;
using Quizzer.Views.QuestionTypes.Editorteile;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Anweisungen zum Spielfeld in eigenen Worten (M81): die KI zerlegt sie in Schritte aus einem festen Wortschatz, das
    /// Programm prüft und beschreibt sie, der Spielleiter hakt an, und erst dann ändert sich etwas.
    /// </summary>
    public sealed class KiUmbau(ISpielaufbauFenster fenster, KiLauf lauf) : UcViewModelBase
    {
        /// <summary>So viele Fragen arbeitet die KI ohne Rückfrage aus. Jede ist ein Aufruf - mehr soll jemand wollen.</summary>
        internal const int SofortBis = 5;

        private IReadOnlyDictionary<Guid, QuestionBase> fragen = new Dictionary<Guid, QuestionBase>();

        /// <summary>Die Wege zur KI. Tests setzen eigene Quellen ein.</summary>
        internal Func<KiHilfeAnfrage, CancellationToken, Task<KiHilfeAntwort>> FrageKi { get; set; } = KiZugang.HilfeAsync;

        internal Func<KiEntwurfAnfrage, CancellationToken, Task<KiEntwurfAntwort>> FrageEntwurf { get; set; } = KiZugang.EntwurfAsync;

        public IReadOnlyList<KiWunsch> Wuensche { get; } =
        [
            new("Nach Schwierigkeit ordnen", "Ordne jede Spalte so, dass oben die leichteste und unten die schwerste Frage liegt."),
            new("Punkte angleichen", "Gleiche die Grundpunkte so an, dass eine Zeile in allen Spalten gleich viel zählt und es nach unten mehr wird."),
            new("Überschriften mit Pfiff", "Gib jeder Spalte eine kurze, witzige Überschrift, die trotzdem verrät, worum es geht."),
            new("Mehr Abwechslung", "Wo das Spiel eintönig ist, ersetze höchstens drei Fragen durch neue mit einem anderen Fragetyp, beim Thema der Spalte."),
            new("Leichter machen", "Mach die schwersten Fragen leichter, höchstens fünf."),
        ];

        public string Anweisung { get => field; set { field = value ?? string.Empty; OnPropertyChanged(); } } = string.Empty;

        public ObservableCollection<KiUmbauzeile> Zeilen { get; } = [];

        /// <summary>Was die KI dazu sagt - auch, was sie nicht kann.</summary>
        public string Antwort { get => field; private set { field = value; OnPropertyChanged(); OnPropertyChanged(nameof(AntwortVisibility)); } } = string.Empty;

        public Visibility AntwortVisibility => Antwort.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public Visibility ZeilenVisibility => Zeilen.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        public string AusarbeitenText => Offene().Count is var n && n == 1 ? "1 Frage ausarbeiten" : $"{n} Fragen ausarbeiten";

        public Visibility AusarbeitenVisibility => Offene().Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        private List<KiUmbauzeile> Offene() => [.. Zeilen.Where(z => z is { Gewaehlt: true, Offen: true })];

        // ---- Anweisen ----

        public ICommand AnweisenCommand => field ??= new AsyncRelayCommand(_ => AnweisenAsync(Anweisung), _ => !lauf.Arbeitet && !string.IsNullOrWhiteSpace(Anweisung));

        public ICommand WunschCommand => field ??= new AsyncRelayCommand(p => AnweisenAsync(((KiWunsch)p!).Anweisung), _ => !lauf.Arbeitet);

        internal Task AnweisenAsync(string anweisung) => lauf.LaufeAsync("Die KI überlegt, was dafür zu tun ist - meist unter einer Minute …", async ct =>
        {
            if (fenster.Spiel is not { } spiel)
                return;

            Leere();
            fragen = await Spielfragen.LoadAsync(spiel);

            var antwort = await FrageKi(new KiHilfeAnfrage
            {
                Art = KiHilfeArt.SpielAnweisung,
                Anweisung = Gekappt(anweisung.Trim()),
                Stand = KiSpielstand.Beschreibe(spiel, fragen),
            }, ct);

            Antwort = Zellkennung.Lesbar(spiel, antwort.Text);

            foreach (var schritt in Spielumbau.Plane(spiel, antwort.Schritte))
            {
                var zeile = new KiUmbauzeile(schritt);
                zeile.PropertyChanged += (_, _) => MeldeOffene();
                Zeilen.Add(zeile);
            }

            OnPropertyChanged(nameof(ZeilenVisibility));
            MeldeOffene();

            if (Offene().Count is > 0 and <= SofortBis)
                await ArbeiteAusAsync(spiel, ct);
            else
                MeldeStand(antwort.VerbleibendHeute);
        });

        private void MeldeOffene()
        {
            OnPropertyChanged(nameof(AusarbeitenText));
            OnPropertyChanged(nameof(AusarbeitenVisibility));
        }

        private void MeldeStand(int? verbleibend) => lauf.Status =
            Zeilen.Count == 0 ? $"Am Spielfeld ist dafür nichts zu ändern{KiZugang.Rest(verbleibend)}."
            : Offene().Count is > 0 and var n ? $"{n} Fragen sind noch auszuarbeiten, jede braucht einen Aufruf{KiZugang.Rest(verbleibend)}. Hake ab, was du nicht willst."
            : $"Vorschlag fertig{KiZugang.Rest(verbleibend)}. Geändert wird erst mit „Übernehmen“.";

        // ---- Ausarbeiten ----

        public ICommand AusarbeitenCommand => field ??= new AsyncRelayCommand(_ => AusarbeitenAsync(), _ => !lauf.Arbeitet);

        internal Task AusarbeitenAsync() => lauf.LaufeAsync("Die KI arbeitet die Fragen aus …", ct => fenster.Spiel is { } spiel ? ArbeiteAusAsync(spiel, ct) : Task.CompletedTask);

        /// <summary>Frage für Frage; was fertig ist, bleibt auch nach Abbruch oder Fehler stehen.</summary>
        private async Task ArbeiteAusAsync(Game spiel, CancellationToken ct)
        {
            var offen = Offene();
            int? rest = null;

            for (var i = 0; i < offen.Count; i++)
            {
                lauf.Status = $"Die KI arbeitet Frage {i + 1} von {offen.Count} aus - {offen[i].Text} …";
                rest = offen[i].Schritt.Aktion == KiSpielaktion.NeueFrage ? await EntwirfAsync(spiel, offen[i], ct) : await UeberarbeiteAsync(offen[i], ct);
            }

            MeldeStand(rest);
        }

        private async Task<int?> UeberarbeiteAsync(KiUmbauzeile zeile, CancellationToken ct)
        {
            if (!fragen.TryGetValue(zeile.Schritt.Zelle!.QuestionBaseId ?? Guid.Empty, out var frage))
            {
                zeile.Scheitert("Diese Frage gibt es nicht mehr.");
                return null;
            }

            var gelesen = KiFragenleser.Lies(frage);
            var antwort = await FrageKi(new KiHilfeAnfrage { Art = KiHilfeArt.FrageUeberarbeiten, Anweisung = zeile.Schritt.Text, Fragen = [gelesen] }, ct);

            if (antwort.Entwurf is not { } roh)
            {
                zeile.Scheitert(antwort.Text.Length > 0 ? antwort.Text : "Die KI hat keine neue Fassung geliefert.");
                return antwort.VerbleibendHeute;
            }

            var entwurf = KiFragenschreiber.Ergaenze(gelesen.Frage, roh);
            var aenderungen = KiFragenvergleich.Vergleiche(gelesen.Frage, entwurf);

            if (KiFragenschreiber.Hindernis(entwurf) is { } grund)
                zeile.Scheitert($"Der Vorschlag der KI ist nicht spielbar: {grund}");
            else if (aenderungen.Count == 0)
                zeile.Scheitert("Die KI würde an dieser Frage nichts ändern.");
            else
                zeile.SetzeFassung(entwurf, aenderungen);

            return antwort.VerbleibendHeute;
        }

        private async Task<int?> EntwirfAsync(Game spiel, KiUmbauzeile zeile, CancellationToken ct)
        {
            var antwort = await FrageEntwurf(Spielumbau.NeueFrage(spiel, zeile.Schritt), ct);
            var grund = "Die KI hat keine Frage geliefert.";

            foreach (var entwurf in antwort.Entwuerfe)
            {
                var (frage, hinweise) = KiEntwurfUebersetzer.Baue(entwurf, Guid.Empty, _ => null, DateTime.Today);

                if (frage != null)
                {
                    zeile.SetzeFrage(entwurf, frage);
                    return antwort.VerbleibendHeute;
                }

                grund = hinweise[^1];
            }

            zeile.Scheitert(grund);
            return antwort.VerbleibendHeute;
        }

        // ---- Übernehmen ----

        public ICommand UebernehmenCommand => field ??= new AsyncRelayCommand(_ => UebernehmenAsync(), _ => !lauf.Arbeitet && Zeilen.Any(z => z is { Gewaehlt: true, Bereit: true }));

        internal async Task UebernehmenAsync()
        {
            if (fenster.Spiel is not { } spiel)
                return;

            var gewaehlt = Zeilen.Where(z => z is { Gewaehlt: true, Bereit: true }).ToList();
            var amFenster = gewaehlt.Select(z => z.Schritt).Where(s => s.Aktion is KiSpielaktion.Spielname or KiSpielaktion.Ueberschrift).ToList();
            IReadOnlyList<string> hinweise = [];

            await fenster.RunLockedAsync(async () => hinweise = await Umbauspeicher.StoreAsync(spiel, [.. gewaehlt.Select(z => z.Arbeit)], DateTime.Today));

            foreach (var schritt in amFenster)
            {
                if (schritt.Aktion == KiSpielaktion.Spielname)
                    fenster.Benenne(schritt.Text);
                else
                    fenster.Ueberschreibe(schritt.Zahl - 1, schritt.Text);
            }

            await fenster.RefreshCellsAsync();
            Leere();
            Anweisung = string.Empty;

            lauf.Status = string.Join("\n", hinweise.Prepend(
                (gewaehlt.Count == 1 ? "Ein Schritt übernommen." : $"{gewaehlt.Count} Schritte übernommen.")
                + (gewaehlt.Any(z => z.Schritt.BrauchtEntwurf) ? " Neue Fakten bitte prüfen." : string.Empty)
                + (amFenster.Count > 0 ? " Name und Überschriften gelten, sobald du im Spielaufbau speicherst." : string.Empty)));
        }

        public ICommand VerwerfenCommand => field ??= new RelayCommand(_ =>
        {
            Leere();
            lauf.Status = "Vorschlag verworfen, am Spiel hat sich nichts geändert.";
        }, _ => !lauf.Arbeitet);

        private void Leere()
        {
            Zeilen.Clear();
            Antwort = string.Empty;
            OnPropertyChanged(nameof(ZeilenVisibility));
            MeldeOffene();
        }

        private static string Gekappt(string text) => text.Length <= KiHilfeAnfrage.MaxAnweisung ? text : text[..KiHilfeAnfrage.MaxAnweisung];
    }
}
