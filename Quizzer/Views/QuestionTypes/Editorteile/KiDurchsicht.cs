using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Server;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>Was die Durchsicht vom Editor braucht.</summary>
    internal interface IDurchsichtEditor : IFrageEditor
    {
        /// <summary>Die Frage mit dem, was gerade in der Typmaske steht. Geschrieben wird dabei nichts.</summary>
        QuestionBase? Stand();

        /// <summary>Holt das Getippte in die Frage, ändert sie und baut alle Masken neu auf.</summary>
        void Aendere(Action<QuestionBase> aenderung);
    }

    /// <summary>Eine Beanstandung der KI, wie sie dasteht.</summary>
    public sealed record KiBefundzeile(string Stufe, bool IstFehler, string Text, string Vorschlag)
    {
        public Visibility VorschlagVisibility => Vorschlag.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        internal static KiBefundzeile Aus(KiBefund befund) => new(
            befund.Stufe switch { KiBefundstufe.Fehler => "Fehler", KiBefundstufe.Warnung => "Achtung", _ => "Tipp" },
            befund.Stufe == KiBefundstufe.Fehler,
            befund.Text,
            befund.Vorschlag is { } v ? $"Vorschlag: {v}" : string.Empty);
    }

    /// <summary>
    /// Die Frage im Editor von der KI prüfen und nach Wunsch überarbeiten lassen (M81), auch eine gespeicherte. Geändert wird
    /// erst mit „Übernehmen", gespeichert erst vom Spielleiter - und bis dahin führt „Rückgängig" zurück.
    /// </summary>
    public sealed class KiDurchsicht : UcViewModelBase
    {
        private readonly IDurchsichtEditor editor;
        private QuestionBase? letzte;
        private Action? zurueck;
        private (string Stand, KiFrageEntwurf Entwurf)? vorschlag;

        internal KiDurchsicht(IDurchsichtEditor editor) => this.editor = editor;

        /// <summary>Der Weg zur KI. Tests setzen eine eigene Quelle ein.</summary>
        internal Func<KiHilfeAnfrage, CancellationToken, Task<KiHilfeAntwort>> FrageKi { get; set; } = KiZugang.HilfeAsync;

        public KiLauf Lauf { get; } = new();

        public Visibility Visibility
            => KiZugang.Moeglich && editor.Question is { } frage && KiFragenleser.Kennt(frage.Typ) ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Die fertigen Wünsche zu diesem Fragetyp.</summary>
        public IReadOnlyList<KiWunsch> Wuensche => editor.Question is { } frage ? KiWunsch.Fuer(frage.Typ) : [];

        private string wunsch = string.Empty;

        public string Wunsch
        {
            get => wunsch;
            set { wunsch = value ?? string.Empty; OnPropertyChanged(); }
        }

        private bool Bereit => !Lauf.Arbeitet && !string.IsNullOrWhiteSpace(editor.Question?.QuestionText);

        // --- Prüfen ---

        public IReadOnlyList<KiBefundzeile> Befunde { get; private set; } = [];

        public string Einschaetzung { get; private set; } = string.Empty;

        public Visibility ErgebnisVisibility => Einschaetzung.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public Visibility BehebenVisibility => Befunde.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        private Difficulty? passendeStufe;

        public string StufeText => $"Auf Stufe {(int?)passendeStufe} stellen";

        public Visibility StufeVisibility => passendeStufe is { } stufe && editor.Question?.Difficulty != stufe ? Visibility.Visible : Visibility.Collapsed;

        public ICommand PruefenCommand => field ??= new AsyncRelayCommand(_ => PruefenAsync(), _ => Bereit);

        internal Task PruefenAsync() => Lauf.LaufeAsync("Die KI prüft Fakten, Eindeutigkeit und Schwierigkeit - meist unter einer Minute …", async ct =>
        {
            if (editor.Stand() is not { } stand)
                return;

            SetzeErgebnis([], null);
            var antwort = await FrageKi(new KiHilfeAnfrage { Art = KiHilfeArt.FragePruefen, Fragen = [KiFragenleser.Lies(stand)] }, ct);
            var urteil = antwort.Einschaetzungen.FirstOrDefault();

            SetzeErgebnis(antwort.Befunde.Select(KiBefundzeile.Aus).ToList(), urteil);
            Lauf.Status = (Befunde.Count == 0 ? "Nichts zu beanstanden" : Befunde.Count == 1 ? "Eine Beanstandung" : $"{Befunde.Count} Beanstandungen")
                + KiZugang.Rest(antwort.VerbleibendHeute) + ". Auch die KI irrt sich - bei Zweifeln nachsehen.";
        });

        private void SetzeErgebnis(IReadOnlyList<KiBefundzeile> befunde, KiEinschaetzung? urteil)
        {
            Befunde = befunde;
            passendeStufe = urteil is { } u ? (Difficulty)u.Schwierigkeit : null;
            Einschaetzung = urteil == null ? string.Empty : Beschreibe(urteil);
            OnPropertyChanged(string.Empty);
        }

        internal static string Beschreibe(KiEinschaetzung urteil) => string.Join(" · ",
            urteil.Fakten switch
            {
                KiFaktenurteil.Stimmt => "Die Fakten stimmen nach Wissen der KI",
                KiFaktenurteil.Falsch => "An den Fakten stimmt etwas nicht",
                _ => "Bei den Fakten ist sich die KI nicht sicher",
            },
            $"etwa {urteil.Wissen} von 100 Gästen wüssten es",
            $"passende Schwierigkeit: Stufe {urteil.Schwierigkeit}");

        public ICommand StufeCommand => field ??= new RelayCommand(_ =>
        {
            if (passendeStufe is { } stufe)
                editor.Aendere(f => f.Difficulty = stufe);

            OnPropertyChanged(nameof(StufeVisibility));
        });

        /// <summary>Der Auftrag, genau die Beanstandungen zu beheben.</summary>
        public ICommand BehebenCommand => field ??= new AsyncRelayCommand(
            _ => UeberarbeiteAsync("Behebe diese Beanstandungen, sonst nichts:\n"
                + string.Join("\n", Befunde.Select((b, i) => $"{i + 1}. {b.Text} {b.Vorschlag}".TrimEnd()))),
            _ => Bereit && Befunde.Count > 0);

        // --- Überarbeiten ---

        public ICommand UeberarbeitenCommand => field ??= new AsyncRelayCommand(_ => UeberarbeiteAsync(Wunsch), _ => Bereit && !string.IsNullOrWhiteSpace(Wunsch));

        public ICommand WunschCommand => field ??= new AsyncRelayCommand(p => UeberarbeiteAsync(((KiWunsch)p!).Anweisung), _ => Bereit);

        public IReadOnlyList<KiFragenaenderung> Aenderungen { get; private set; } = [];

        public string Erklaerung { get; private set; } = string.Empty;

        public Visibility VorschlagVisibility => vorschlag == null ? Visibility.Collapsed : Visibility.Visible;

        internal Task UeberarbeiteAsync(string anweisung) => Lauf.LaufeAsync("Die KI überarbeitet die Frage - meist unter einer Minute …", async ct =>
        {
            if (editor.Stand() is not { } stand)
                return;

            SetzeVorschlag(null, [], string.Empty);

            var gelesen = KiFragenleser.Lies(stand);
            var antwort = await FrageKi(new KiHilfeAnfrage { Art = KiHilfeArt.FrageUeberarbeiten, Anweisung = Gekappt(anweisung.Trim()), Fragen = [gelesen] }, ct);

            if (antwort.Entwurf is not { } roh)
            {
                Lauf.Status = antwort.Text.Length > 0 ? antwort.Text : "Die KI hat keinen Vorschlag geliefert. Den Wunsch anders formulieren hilft meistens.";
                return;
            }

            var entwurf = KiFragenschreiber.Ergaenze(gelesen.Frage, roh);
            var aenderungen = KiFragenvergleich.Vergleiche(gelesen.Frage, entwurf);

            if (KiFragenschreiber.Hindernis(entwurf) is { } grund)
                Lauf.Status = $"Der Vorschlag der KI ist nicht spielbar: {grund} Bitte noch einmal versuchen.";
            else if (aenderungen.Count == 0)
                Lauf.Status = "Die KI würde nichts ändern. " + antwort.Text;
            else
            {
                SetzeVorschlag((Fingerabdruck(gelesen.Frage), entwurf), aenderungen, antwort.Text);
                Lauf.Status = $"Vorschlag fertig{KiZugang.Rest(antwort.VerbleibendHeute)}. Geändert wird erst mit „Übernehmen“.";
            }
        });

        private void SetzeVorschlag((string, KiFrageEntwurf)? neu, IReadOnlyList<KiFragenaenderung> aenderungen, string erklaerung)
        {
            vorschlag = neu;
            Aenderungen = aenderungen;
            Erklaerung = erklaerung;
            OnPropertyChanged(string.Empty);
        }

        public ICommand UebernehmenCommand => field ??= new RelayCommand(_ => Uebernimm(), _ => vorschlag != null && !Lauf.Arbeitet);

        public ICommand VerwerfenCommand => field ??= new RelayCommand(_ =>
        {
            SetzeVorschlag(null, [], string.Empty);
            Lauf.Status = "Vorschlag verworfen, die Frage ist unverändert.";
        });

        private void Uebernimm()
        {
            if (vorschlag is not { } v || editor.Stand() is not { } stand)
                return;

            if (Fingerabdruck(KiFragenleser.Lies(stand).Frage) != v.Stand && !UserPrompt.Confirm(
                "Du hast die Frage geändert, seit die KI ihren Vorschlag gemacht hat. Übernehmen ersetzt auch deine Änderungen.\n\nTrotzdem übernehmen?", "Vorschlag der KI"))
                return;

            IReadOnlyList<string> hinweise = [];

            editor.Aendere(frage =>
            {
                zurueck = KiFragenschreiber.Merke(frage);
                hinweise = KiFragenschreiber.Wende(frage, v.Entwurf, DateTime.Today);
            });

            // Was die Prüfung sagte, galt der alten Fassung.
            SetzeErgebnis([], null);
            SetzeVorschlag(null, [], string.Empty);
            Lauf.Status = string.Join("\n", hinweise.Prepend("Übernommen, noch nicht gespeichert. Neue Fakten bitte prüfen."));
        }

        public Visibility RueckgaengigVisibility => zurueck == null ? Visibility.Collapsed : Visibility.Visible;

        public ICommand RueckgaengigCommand => field ??= new RelayCommand(_ =>
        {
            if (zurueck is not { } weg)
                return;

            zurueck = null;
            editor.Aendere(_ => weg());
            OnPropertyChanged(nameof(RueckgaengigVisibility));
            Lauf.Status = "Die Fassung vor der Überarbeitung steht wieder da.";
        });

        /// <summary>Im Editor steht etwas Neues. Dieselbe Frage frisch geladen behält ihre Beanstandungen, eine andere beginnt leer.</summary>
        internal void MeldeFrage()
        {
            var frage = editor.Question;

            if (ReferenceEquals(frage, letzte))
                return;

            var dieselbe = frage != null && letzte != null && frage.Id != Guid.Empty && frage.Id == letzte.Id;
            letzte = frage;
            zurueck = null; // Es führt auf die Objekte der alten Fassung.

            if (!dieselbe)
            {
                Lauf.Beende();
                Lauf.Status = string.Empty;
                SetzeErgebnis([], null);
                SetzeVorschlag(null, [], string.Empty);
            }

            OnPropertyChanged(string.Empty);
        }

        private static string Fingerabdruck(KiFrageEntwurf entwurf) => JsonSerializer.Serialize(entwurf);

        private static string Gekappt(string text) => text.Length <= KiHilfeAnfrage.MaxAnweisung ? text : text[..KiHilfeAnfrage.MaxAnweisung];
    }
}
