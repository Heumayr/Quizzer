using Quizzer.Base;
using Quizzer.Client;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.QuestionTypes;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Quizzer.Server.Einreichungen
{
    /// <summary>
    /// „Einreichungen" (M51, Nr. 14): Fragen von Freunden ansehen und freigeben oder ablehnen, Einladungslinks
    /// verwalten. In den Katalog kommt eine Frage nur über <see cref="FreigebenCommand"/>.
    /// </summary>
    public sealed class EinreichungenViewModel : ViewModelBase
    {
        private const string Titel = "Einreichungen";

        /// <summary>Für Tests ersetzbar: die Zwischenablage und der Frageneditor.</summary>
        internal static Action<string> Kopiere { get; set; } = Clipboard.SetText;

        internal static Func<QuestionBase, Task> OeffneEditor { get; set; } = OeffneEditorAsync;

        public ObservableCollection<EinreichLinkZeile> Links { get; } = new();

        public ObservableCollection<EinreichungZeile> Einreichungen { get; } = new();

        public ObservableCollection<Category> Kategorien { get; } = new();

        public int[] Laufzeiten { get; } = [7, 30, 90, 180];

        public Array Schwierigkeiten { get; } = Enum.GetValues(typeof(Difficulty));

        public string Adresse { get; set; } = string.Empty;

        public string NeuerName { get; set; } = string.Empty;

        public int Laufzeit { get; set; } = 30;

        public Category? Kategorie { get; set; }

        public int Punkte { get; set; } = 100;

        public Difficulty Schwierigkeit { get; set; } = Difficulty.Level1;

        private EinreichungZeile? auswahl;
        private byte[]? bild;
        private string message = string.Empty;

        public EinreichungZeile? Auswahl
        {
            get => auswahl;
            set
            {
                auswahl = value;
                bild = null;
                Schwierigkeit = (Difficulty)(value?.Einreichung.Entwurf.Schwierigkeit ?? (int)Difficulty.Level1);
                OnPropertyChanged();
                OnPropertyChanged(nameof(Schwierigkeit));
                OnPropertyChanged(nameof(Bild));
                OnPropertyChanged(nameof(DetailVisibility));
                BildGeladen = LadeBildAsync(value);
            }
        }

        /// <summary>Das laufende Laden des Bildes - die Freigabe wartet darauf.</summary>
        internal Task BildGeladen { get; private set; } = Task.CompletedTask;

        public BitmapSource? Bild => bild == null ? null : AlsBitmap(bild);

        public Visibility DetailVisibility => Auswahl == null ? Visibility.Collapsed : Visibility.Visible;

        public Visibility LeerVisibility => Einreichungen.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public string Message
        {
            get => message;
            private set { message = value; OnPropertyChanged(); }
        }

        protected override async Task OnloadAsync()
        {
            Adresse = Einladungslink.Vorgabe(UserSettings.Load().EinreichAdresse, ServerSession.Api?.BaseAddress);
            OnPropertyChanged(nameof(Adresse));

            using (var ctrl = new CategoriesController())
                foreach (var kategorie in (await ctrl.GetAllAsync()).OrderBy(k => k.Designation))
                    Kategorien.Add(kategorie);

            Kategorie = Kategorien.FirstOrDefault();
            OnPropertyChanged(nameof(Kategorie));

            await AmServerAsync(LadeAsync);
        }

        public override Task VMSaveAsync() => Task.CompletedTask;

        private async Task LadeAsync(QuizzerApiClient api)
        {
            var stand = await api.GetEinreichungenAsync();

            Links.Clear();
            foreach (var link in stand.Links)
                Links.Add(new EinreichLinkZeile(link));

            Einreichungen.Clear();
            foreach (var einreichung in stand.Einreichungen)
                Einreichungen.Add(new EinreichungZeile(einreichung));

            Auswahl = Einreichungen.FirstOrDefault();
            OnPropertyChanged(nameof(LeerVisibility));
        }

        private async Task LadeBildAsync(EinreichungZeile? zeile)
        {
            if (zeile?.Einreichung.BildTyp == null)
                return;

            await AmServerAsync(async api =>
            {
                var roh = await api.GetEinreichungBildAsync(zeile.Einreichung.Id);
                var fertig = roh == null ? null : await Task.Run(() => Einreichungsbild.Aufbereiten(roh));

                if (Auswahl != zeile)
                    return;

                bild = fertig;
                OnPropertyChanged(nameof(Bild));

                if (fertig == null)
                    Message = "Das Bild dieser Einreichung lässt sich nicht lesen.";
            });
        }

        private AsyncRelayCommand? neuerLinkCommand;

        public ICommand NeuerLinkCommand => neuerLinkCommand ??= new AsyncRelayCommand(_ => AmServerAsync(async api =>
        {
            // Erst die Adresse: ein Link, den niemand öffnen kann, soll gar nicht entstehen.
            if (Einladungslink.Baue(Adresse, string.Empty, out var fehler) == null)
            {
                Message = fehler;
                return;
            }

            var link = await api.CreateEinreichLinkAsync(new NeuerEinreichLink(NeuerName, Laufzeit));
            Links.Add(new EinreichLinkZeile(link));
            NeuerName = string.Empty;
            OnPropertyChanged(nameof(NeuerName));
            KopiereLink(link);
        }));

        private RelayCommand? kopierenCommand;

        public ICommand KopierenCommand => kopierenCommand ??= new RelayCommand(p =>
        {
            if (p is EinreichLinkZeile zeile)
                KopiereLink(zeile.Link);
        });

        private void KopiereLink(EinreichLinkDto link)
        {
            if (Einladungslink.Baue(Adresse, link.Code, out var fehler) is not { } text)
            {
                Message = fehler;
                return;
            }

            UserSettings.SaveEinreichAdresse(Adresse);
            Kopiere(text);
            Message = $"Der Link für „{link.Name}“ ist in der Zwischenablage. Wer ihn hat, kann bis {link.GueltigBis.LocalDateTime:dd.MM.yyyy} Fragen einreichen.";
        }

        private AsyncRelayCommand? beendenCommand;

        public ICommand BeendenCommand => beendenCommand ??= new AsyncRelayCommand(async p =>
        {
            if (p is not EinreichLinkZeile zeile
                || !UserPrompt.Confirm($"Den Link „{zeile.Name}“ beenden? Danach kann niemand mehr darüber einreichen. Schon Eingereichtes bleibt hier stehen.", Titel))
                return;

            await AmServerAsync(async api =>
            {
                await api.DeleteEinreichLinkAsync(zeile.Link.Id);
                Links.Remove(zeile);
                Message = $"Der Link „{zeile.Name}“ gilt nicht mehr.";
            });
        });

        private AsyncRelayCommand? freigebenCommand;

        public ICommand FreigebenCommand => freigebenCommand ??= new AsyncRelayCommand(_ => FreigebenAsync(bearbeiten: false), _ => Auswahl != null);

        private AsyncRelayCommand? bearbeitenCommand;

        /// <summary>Gibt frei und öffnet die Frage gleich im Editor - zum Ausbessern von Text und Schritten.</summary>
        public ICommand BearbeitenCommand => bearbeitenCommand ??= new AsyncRelayCommand(_ => FreigebenAsync(bearbeiten: true), _ => Auswahl != null);

        private async Task FreigebenAsync(bool bearbeiten)
        {
            await BildGeladen;

            if (Auswahl is not { } zeile)
                return;

            if (Kategorie is not { } kategorie)
            {
                Message = "Bitte zuerst eine Kategorie wählen.";
                return;
            }

            if (zeile.Einreichung.BildTyp != null && bild == null
                && !UserPrompt.Confirm("Das Bild zu dieser Frage fehlt. Trotzdem ohne Bild freigeben?", Titel))
                return;

            zeile.Einreichung.Entwurf.Punkte = Punkte;
            zeile.Einreichung.Entwurf.Schwierigkeit = (int)Schwierigkeit;

            var ergebnis = await EinreichungFreigabe.UebernimmAsync(zeile.Einreichung, kategorie.Id, bild);
            if (ergebnis.Frage is not { } frage)
            {
                Message = string.Join(" ", ergebnis.Hinweise);
                return;
            }

            var meldung = string.Join(" ", [$"Freigegeben: „{frage.Designation}“ steht im Fragenkatalog.", .. ergebnis.Hinweise]);

            // Bleibt sie am Server stehen, schadet das nicht: eine zweite Freigabe trifft dieselbe Frage.
            if (await AmServerAsync(api => api.DeleteEinreichungAsync(zeile.Einreichung.Id)))
                Entferne(zeile, meldung);
            else
                Message = meldung + " Der Server hat die Einreichung aber nicht entfernt. Gib sie später noch einmal frei, die Frage wird dabei nicht doppelt angelegt.";

            if (bearbeiten)
                await OeffneEditor(frage);
        }

        private AsyncRelayCommand? ablehnenCommand;

        public ICommand AblehnenCommand => ablehnenCommand ??= new AsyncRelayCommand(async _ =>
        {
            if (Auswahl is not { } zeile
                || !UserPrompt.Confirm($"Die Frage von {zeile.Einreichung.Von} ablehnen? Sie wird am Server gelöscht und lässt sich nicht zurückholen.", Titel))
                return;

            await AmServerAsync(async api =>
            {
                await api.DeleteEinreichungAsync(zeile.Einreichung.Id);
                Entferne(zeile, "Abgelehnt und gelöscht.");
            });
        }, _ => Auswahl != null);

        /// <summary>Nimmt die erledigte Zeile heraus und wählt die nächste, damit man zügig durchkommt.</summary>
        private void Entferne(EinreichungZeile zeile, string meldung)
        {
            var stelle = Einreichungen.IndexOf(zeile);
            Einreichungen.Remove(zeile);
            Auswahl = Einreichungen.Count == 0 ? null : Einreichungen[Math.Min(stelle, Einreichungen.Count - 1)];
            OnPropertyChanged(nameof(LeerVisibility));
            Message = meldung;
        }

        /// <summary>Ein Fehler des Servers wird zur Meldung im Fenster, nicht zum Absturzfenster.</summary>
        private async Task<bool> AmServerAsync(Func<QuizzerApiClient, Task> arbeit)
        {
            if (ServerSession.Api is not { } api)
                return false;

            try
            {
                await arbeit(api);
                return true;
            }
            catch (Exception ex) when (ex is ApiException or ServerUnreachableException)
            {
                Message = ex.Message;
                return false;
            }
        }

        private static async Task OeffneEditorAsync(QuestionBase frage)
        {
            var fenster = new EditQuestionsView();
            if (fenster.DataContext is not EditQuestionViewModel editor)
                return;

            editor.EineFrage = true;
            await editor.SetModel(frage);
            fenster.ShowDialog();
        }

        private static BitmapSource AlsBitmap(byte[] png)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = new MemoryStream(png);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
}
