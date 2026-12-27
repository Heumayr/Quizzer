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
    /// <summary>Eine Beanstandung am Spiel mit ihrem Ort; angehakt geht sie an den Umbau.</summary>
    public sealed class Spielbefundzeile(Game spiel, KiBefund befund, GameGridCoordinate? zelle)
    {
        public KiBefundzeile Befund { get; } = KiBefundzeile.Aus(new KiBefund
        {
            Stufe = befund.Stufe,
            Text = Zellkennung.Lesbar(spiel, befund.Text),
            Vorschlag = befund.Vorschlag is { } v ? Zellkennung.Lesbar(spiel, v) : null,
        });

        public string Ort { get; } = zelle == null ? "Ganzes Spiel" : Zellkennung.Name(spiel, zelle);

        public GameGridCoordinate? Zelle { get; } = zelle;

        public bool Gewaehlt { get; set; } = true;

        public Visibility OeffnenVisibility => Zelle == null ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Im Wortlaut der KI, mit ihren Kennungen.</summary>
        internal string Auftrag => $"- {(Zelle is { } z ? Zellkennung.Von(z) + ": " : string.Empty)}{befund.Text} {befund.Vorschlag}".TrimEnd();
    }

    /// <summary>Das ganze Spiel von der KI prüfen lassen (M81): als Ganzes in einem Aufruf, auf Wunsch jede Frage einzeln dazu.</summary>
    public sealed class KiSpielpruefung(ISpielaufbauFenster fenster, KiLauf lauf, KiUmbau umbau) : UcViewModelBase
    {
        /// <summary>So weit darf die eingestellte Stufe von der Einschätzung der KI weg sein, ohne dass es dasteht.</summary>
        private const int StufenToleranz = 3;

        /// <summary>Der Weg zur KI. Tests setzen eine eigene Quelle ein.</summary>
        internal Func<KiHilfeAnfrage, CancellationToken, Task<KiHilfeAntwort>> FrageKi { get; set; } = KiZugang.HilfeAsync;

        public ObservableCollection<Spielbefundzeile> Befunde { get; } = [];

        public string Gesamteindruck { get => field; private set { field = value; OnPropertyChanged(); OnPropertyChanged(nameof(GesamteindruckVisibility)); } } = string.Empty;

        public Visibility GesamteindruckVisibility => Gesamteindruck.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public Visibility BehebenVisibility => Befunde.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Auch Fakten, Eindeutigkeit und Schwierigkeit jeder einzelnen Frage - das kostet weitere Aufrufe.</summary>
        public bool AuchEinzeln { get => field; set { field = value; OnPropertyChanged(); OnPropertyChanged(nameof(Aufwand)); } }

        public string Aufwand
        {
            get
            {
                var anzahl = 1 + (AuchEinzeln ? (Pruefbare().Count() + KiHilfeAnfrage.MaxFragen - 1) / KiHilfeAnfrage.MaxFragen : 0);
                return anzahl == 1 ? "Braucht einen Aufruf der KI." : $"Braucht {anzahl} Aufrufe der KI, je etwa eine halbe bis eine Minute.";
            }
        }

        /// <summary>Gespielte Fragen ändert niemand mehr, und Minispiele haben nichts zu prüfen.</summary>
        private IEnumerable<GameGridCoordinate> Pruefbare() => (fenster.Spiel?.GameGridCoordinates ?? [])
            .Where(z => !Zellentausch.IsLocked(z) && z.QuestionBase is { } frage && KiFragenleser.Kennt(frage.Typ))
            .OrderBy(z => z.X).ThenBy(z => z.Y);

        public ICommand PruefenCommand => field ??= new AsyncRelayCommand(
            _ => PruefenAsync(), _ => !lauf.Arbeitet && fenster.Spiel?.GameGridCoordinates.Any(z => z.HatFrage) == true);

        internal Task PruefenAsync() => lauf.LaufeAsync("Die KI sieht sich das ganze Spiel an - meist unter einer Minute …", async ct =>
        {
            if (fenster.Spiel is not { } spiel)
                return;

            Befunde.Clear();
            Gesamteindruck = string.Empty;

            var fragen = await Spielfragen.LoadAsync(spiel);
            var antwort = await FrageKi(new KiHilfeAnfrage { Art = KiHilfeArt.SpielPruefen, Stand = KiSpielstand.Beschreibe(spiel, fragen) }, ct);

            Gesamteindruck = Zellkennung.Lesbar(spiel, antwort.Text);
            Nimm(spiel, antwort.Befunde);
            var rest = antwort.VerbleibendHeute;

            if (AuchEinzeln)
            {
                var portionen = Pruefbare().Where(z => fragen.ContainsKey(z.QuestionBaseId ?? Guid.Empty)).Chunk(KiHilfeAnfrage.MaxFragen).ToList();

                for (var i = 0; i < portionen.Count; i++)
                {
                    lauf.Status = $"Die KI prüft die einzelnen Fragen, Aufruf {i + 1} von {portionen.Count} …";
                    rest = await PruefeEinzelnAsync(spiel, portionen[i], fragen, ct);
                }
            }

            lauf.Status = (Befunde.Count == 0 ? "Nichts zu beanstanden" : Befunde.Count == 1 ? "Eine Beanstandung" : $"{Befunde.Count} Beanstandungen")
                + KiZugang.Rest(rest) + ". Auch die KI irrt sich - bei Zweifeln nachsehen.";
        });

        private async Task<int?> PruefeEinzelnAsync(Game spiel, GameGridCoordinate[] zellen, IReadOnlyDictionary<Guid, QuestionBase> fragen, CancellationToken ct)
        {
            var antwort = await FrageKi(new KiHilfeAnfrage
            {
                Art = KiHilfeArt.FragePruefen,
                Fragen = [.. zellen.Select(z => KiFragenleser.Lies(fragen[z.QuestionBaseId!.Value], Zellkennung.Von(z)))],
            }, ct);

            Nimm(spiel, antwort.Befunde);

            foreach (var urteil in antwort.Einschaetzungen)
            {
                if (Zellkennung.Finde(spiel, urteil.Kennung) is { QuestionBase: { } frage } zelle && Math.Abs((int)frage.Difficulty - urteil.Schwierigkeit) > StufenToleranz)
                    Zeige(spiel, zelle, new KiBefund
                    {
                        Stufe = KiBefundstufe.Tipp,
                        Text = $"„{frage.Designation.Trim()}“ steht auf Stufe {(int)frage.Difficulty}, die KI hält Stufe {urteil.Schwierigkeit} für passend.",
                        Vorschlag = $"Schwierigkeit auf {urteil.Schwierigkeit} setzen.",
                    });
            }

            return antwort.VerbleibendHeute;
        }

        private void Nimm(Game spiel, IEnumerable<KiBefund> befunde)
        {
            foreach (var befund in befunde)
                Zeige(spiel, Zellkennung.Finde(spiel, befund.Kennung), befund);
        }

        private void Zeige(Game spiel, GameGridCoordinate? zelle, KiBefund befund)
        {
            Befunde.Add(new Spielbefundzeile(spiel, befund, zelle));
            OnPropertyChanged(nameof(BehebenVisibility));
        }

        /// <summary>Öffnet die Zelle. Mit einem offenen Vorschlag daneben ginge das nicht: er meint den Stand davor.</summary>
        public ICommand OeffnenCommand => field ??= new AsyncRelayCommand(
            p => fenster.OpenCellAsync(((Spielbefundzeile)p!).Zelle!), _ => !lauf.Arbeitet && umbau.Zeilen.Count == 0);

        public ICommand BehebenCommand => field ??= new AsyncRelayCommand(
            _ => umbau.AnweisenAsync("Behebe diese Beanstandungen, sonst nichts:\n" + string.Join("\n", Befunde.Where(b => b.Gewaehlt).Select(b => b.Auftrag))),
            _ => !lauf.Arbeitet && Befunde.Any(b => b.Gewaehlt));
    }
}
