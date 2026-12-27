using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Schrittbau;
using Quizzer.Logic.Bilder;
using Quizzer.Logic.Ki;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>
    /// Gesuchte Bilder zu den Stellen einer Frage (M77): je Stelle die Treffer als Kacheln, das beste gleich eingesetzt, ein Klick
    /// tauscht es. Mit KI kommen die Suchworte aus dem Entwurf, ohne KI aus Antworten und Auflösung.
    /// </summary>
    public sealed class Bildvorschlaege : UcViewModelBase
    {
        /// <summary>Ein Treffer zum Anklicken.</summary>
        public sealed class Kachel(Bildtreffer treffer, ImageSource? vorschau, Func<Kachel, Task> waehle) : UcViewModelBase
        {
            private bool istGewaehlt;

            internal Bildtreffer Treffer { get; } = treffer;

            public ImageSource? Vorschau { get; } = vorschau;

            public string Erklaerung => $"{Treffer.Titel}\n{string.Join(" · ", new[] { Treffer.Urheber, Treffer.Rechte }.Where(t => t.Length > 0))}\n\nKlick setzt dieses Bild ein.";

            public bool IstGewaehlt
            {
                get => istGewaehlt;
                internal set { istGewaehlt = value; OnPropertyChanged(); }
            }

            public ICommand WaehleCommand => field ??= new AsyncRelayCommand(_ => waehle(this));
        }

        /// <summary>Eine Stelle der Frage mit ihren Treffern.</summary>
        public sealed class Stelle : UcViewModelBase
        {
            private readonly Bildvorschlaege eigner;
            private string suchworte;
            private string status = string.Empty;

            internal Stelle(Bildvorschlaege eigner, Bildplatz platz)
            {
                this.eigner = eigner;
                Platz = platz;
                suchworte = platz.Suchworte;
            }

            internal Bildplatz Platz { get; }

            /// <summary>Das Bild, das von hier eingesetzt wurde - für den Nachweis in den Notizen.</summary>
            internal string? Nachweis { get; set; }

            public string Titel => Platz.Titel;

            public ObservableCollection<Kachel> Kacheln { get; } = new();

            public string Suchworte
            {
                get => suchworte;
                set { suchworte = value ?? string.Empty; OnPropertyChanged(); }
            }

            public string Status
            {
                get => status;
                internal set { status = value; OnPropertyChanged(); }
            }

            public ICommand SucheCommand => field ??= new AsyncRelayCommand(
                _ => eigner.SucheAsync(this, setzeEin: false), _ => !string.IsNullOrWhiteSpace(Suchworte));

            public ICommand EntferneCommand => field ??= new RelayCommand(_ => eigner.Entferne(this));
        }

        private readonly IKiEditor editor;
        private CancellationTokenSource abbruch = new();

        internal Bildvorschlaege(IKiEditor editor) => this.editor = editor;

        /// <summary>Eine Suche für das ganze Programm: ein <see cref="System.Net.Http.HttpClient"/> soll leben, nicht je Frage neu entstehen.</summary>
        private static readonly Lazy<IBildersuche> Standardsuche = new(() => new Bildersuche());

        /// <summary>Tests setzen eine eigene Quelle ein.</summary>
        internal IBildersuche Suche { get => field ??= Standardsuche.Value; set; }

        public ObservableCollection<Stelle> Stellen { get; } = new();

        public Visibility Visibility => Stellen.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>„Bilder suchen" ohne KI - wo es Antworten oder eine Auflösung gibt, die ein Bild zeigen können.</summary>
        public Visibility KnopfVisibility
            => editor.Question is { } frage && QuestionTypeProfiles.For(frage.Typ).FinishShowsMedium && frage.Typ is not (QuestionType.Song or QuestionType.TrueFalse)
                ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Sucht zu dem, was in der Maske steht: Antworten und Auflösung. Braucht keine KI.</summary>
        public ICommand SucheZurFrageCommand => field ??= new AsyncRelayCommand(_ =>
        {
            var plaetze = PlaetzeAusMaske();

            if (plaetze.Count == 0)
            {
                UserPrompt.Inform("Erst die Antworten oder die Auflösung eintragen - danach wird gesucht.", "Bilder suchen");
                return Task.CompletedTask;
            }

            return ZeigeAsync(plaetze);
        });

        internal List<Bildplatz> PlaetzeAusMaske()
        {
            var plaetze = new List<Bildplatz>();

            if (editor.Question is not { } frage || editor.Zeileneditor is not { } maske)
                return plaetze;

            void Nimm(StepZeile? zeile, string titel)
            {
                if (zeile != null && !string.IsNullOrWhiteSpace(zeile.Text))
                    plaetze.Add(new Bildplatz(zeile.Schritt.Id, titel, Bezeichnung.AusFragetext(zeile.Text, 80).TrimEnd(' ', '…')));
            }

            // Bei Hinweisen wäre der Text ein Satz und kein Suchwort.
            if (frage.Typ is QuestionType.MultipleChoice or QuestionType.Ordering or QuestionType.Matching)
            {
                for (var i = 0; i < maske.Zeilen.Count; i++)
                    Nimm(maske.Zeilen[i], $"Antwort {i + 1}");
            }

            if (maske.AbschlussMediumVisibility == Visibility.Visible)
                Nimm(maske.Abschluss, "Auflösung");

            return plaetze.Take(KiEntwurfUebersetzer.MaxBildplaetze).ToList();
        }

        /// <summary>Zeigt die Stellen, sucht zu jeder und setzt den ersten Treffer ein, wo noch kein Medium hängt.</summary>
        internal async Task ZeigeAsync(IReadOnlyList<Bildplatz> plaetze)
        {
            Verwirf();

            foreach (var platz in plaetze)
                Stellen.Add(new Stelle(this, platz) { Status = "Wartet …" });

            OnPropertyChanged(nameof(Visibility));

            // Nacheinander: Wikimedia bittet darum, und die erste Stelle steht so am schnellsten da.
            var ct = abbruch.Token;
            foreach (var stelle in Stellen.ToList())
            {
                if (ct.IsCancellationRequested)
                    return;

                await SucheAsync(stelle, setzeEin: true);
            }
        }

        /// <summary>Eine andere Frage steht im Editor, oder er schließt: laufende Suchen enden, ihre Bilder kommen nirgends mehr an.</summary>
        internal void Verwirf()
        {
            abbruch.Cancel();
            abbruch = new CancellationTokenSource();
            Stellen.Clear();
            OnPropertyChanged(nameof(Visibility));
            OnPropertyChanged(nameof(KnopfVisibility));
        }

        internal async Task SucheAsync(Stelle stelle, bool setzeEin)
        {
            var ct = abbruch.Token;
            stelle.Status = "Sucht … Wenn Wikimedia gerade bremst, dauert es bis zu einer Minute.";
            stelle.Kacheln.Clear();

            try
            {
                foreach (var treffer in await Suche.SucheAsync(stelle.Suchworte, ct))
                {
                    var vorschau = await VorschauAsync(treffer, ct);
                    ct.ThrowIfCancellationRequested();

                    if (vorschau != null)
                        stelle.Kacheln.Add(new Kachel(treffer, vorschau, k => WaehleAsync(stelle, k)));
                }

                stelle.Status = stelle.Kacheln.Count == 0 ? "Nichts gefunden. Mit anderen Worten suchen?" : string.Empty;

                if (setzeEin && stelle.Kacheln.Count > 0 && !HatMedium(stelle.Platz))
                    await WaehleAsync(stelle, stelle.Kacheln[0]);
            }
            catch (OperationCanceledException)
            {
                // Eine andere Frage steht da - diese Stelle sieht niemand mehr.
            }
            catch (KiFehler e)
            {
                stelle.Status = e.Message;
            }
        }

        /// <summary>Ein Vorschaubild, das nicht kommt oder sich nicht lesen lässt, kostet nur seine Kachel.</summary>
        private async Task<ImageSource?> VorschauAsync(Bildtreffer treffer, CancellationToken ct)
        {
            try
            {
                return Lies((await Suche.VorschauAsync(treffer, ct)).Inhalt);
            }
            catch (Exception e) when (e is KiFehler or NotSupportedException or FileFormatException or IOException or ArgumentException)
            {
                return null;
            }
        }

        private static BitmapImage Lies(byte[] inhalt)
        {
            var bild = new BitmapImage();
            bild.BeginInit();
            bild.CacheOption = BitmapCacheOption.OnLoad;
            bild.DecodePixelHeight = 180;
            bild.StreamSource = new MemoryStream(inhalt);
            bild.EndInit();
            bild.Freeze();
            return bild;
        }

        internal async Task WaehleAsync(Stelle stelle, Kachel kachel)
        {
            var ct = abbruch.Token;
            stelle.Status = "Lädt das Bild …";

            try
            {
                var daten = await Suche.LadeAsync(kachel.Treffer, ct);
                ct.ThrowIfCancellationRequested();

                var datei = await Task.Run(() => Bildablage.Lege(kachel.Treffer.Titel, daten.MediaType, daten.Inhalt), ct);
                ct.ThrowIfCancellationRequested();

                if (!SetzeEin(stelle.Platz, datei))
                {
                    stelle.Status = "Diese Zeile gibt es nicht mehr.";
                    return;
                }

                foreach (var k in stelle.Kacheln)
                    k.IstGewaehlt = k == kachel;

                VermerkeNachweis(stelle, Quellenlinks.Bildnachweis + kachel.Treffer.Nachweis);
                stelle.Status = string.Empty;
            }
            catch (OperationCanceledException)
            {
                // Wie bei der Suche.
            }
            catch (Exception e) when (e is KiFehler || Bildablage.IstMeldung(e))
            {
                stelle.Status = "Das Bild ließ sich nicht übernehmen: " + e.Message;
            }
        }

        private void Entferne(Stelle stelle)
        {
            SetzeEin(stelle.Platz, null);

            foreach (var k in stelle.Kacheln)
                k.IstGewaehlt = false;

            VermerkeNachweis(stelle, null);
        }

        private StepZeile? Zeile(Bildplatz platz)
            => editor.Zeileneditor is not { } maske || platz.SchrittId is not { } id
                ? null
                : maske.Zeilen.Append(maske.Abschluss).FirstOrDefault(z => z?.Schritt.Id == id);

        private bool HatMedium(Bildplatz platz)
            => platz.SchrittId == null
                ? editor.Question is RevealQuestion { ImageFileName.Length: > 0 }
                : Zeile(platz)?.HatMedium == true;

        /// <summary>Setzt oder nimmt (<c>null</c>) das Bild an seiner Stelle - in der Maske, gespeichert wird wie immer erst später.</summary>
        private bool SetzeEin(Bildplatz platz, string? datei)
        {
            if (platz.SchrittId == null)
            {
                if (editor.Question is not RevealQuestion aufdecken)
                    return false;

                aufdecken.ImageFileName = datei ?? string.Empty;
                editor.AufdeckbildGeaendert();
            }
            else if (Zeile(platz) is { } zeile)
            {
                zeile.Schritt.ResourceFileName = datei ?? string.Empty;
                zeile.Schritt.ResourceTyp = datei == null ? ResourceType.None : ResourceType.Image;
                zeile.Schritt.MediaStartMs = zeile.Schritt.MediaEndMs = 0;
                zeile.MeldeAlles();
            }
            else
            {
                return false;
            }

            editor.Revalidate();
            return true;
        }

        /// <summary>Urheber und Lizenz gehören zum Bild: eine Zeile in den Notizen, die beim Tausch mitgeht.</summary>
        private void VermerkeNachweis(Stelle stelle, string? neu)
        {
            if (editor.Question is not { } frage)
                return;

            var zeilen = (frage.Notes ?? string.Empty).Split('\n').Select(z => z.TrimEnd('\r')).ToList();

            if (stelle.Nachweis != null)
                zeilen.Remove(stelle.Nachweis);

            if (neu != null)
                zeilen.Add(neu);

            stelle.Nachweis = neu;
            frage.Notes = string.Join(Environment.NewLine, zeilen).Trim();
            editor.NotizenGeaendert();
        }
    }

    /// <summary>
    /// Schreibt ein Bild aus dem Speicher in den Ressourcenordner - über denselben Weg wie der Medienknopf, damit Name und
    /// Umwandlung nach PNG gleich sind.
    /// </summary>
    internal static class Bildablage
    {
        internal static bool IstMeldung(Exception e)
            => e is IOException or UnauthorizedAccessException or FormatException or NotSupportedException or ArgumentException or InvalidOperationException;

        /// <param name="ziel">Der Ordner für das fertige Bild; ohne Angabe der für die Medien der Fragen.</param>
        internal static string Lege(string name, string mediaType, byte[] inhalt, string? ziel = null)
        {
            var endung = mediaType switch
            {
                "image/jpeg" => ".jpg",
                "image/gif" => ".gif",
                "image/webp" => ".webp",
                _ => ".png",
            };

            var ordner = Path.Combine(Path.GetTempPath(), "quizzer-ki-" + Guid.NewGuid().ToString("N"));
            var temp = Path.Combine(ordner, Dateiname(name) + endung);

            try
            {
                Directory.CreateDirectory(ordner);
                File.WriteAllBytes(temp, inhalt);
                return FileHelper.HandleSelectedResourceFile(temp, ziel ?? Settings.ResourceRootFolder).Filename;
            }
            finally
            {
                try { Directory.Delete(ordner, recursive: true); } catch (IOException) { }
            }
        }

        /// <summary>Titel aus Commons kommen in jeder Schrift; der Name wandert über den Abgleich auch auf den Server unter Linux.</summary>
        internal static string Dateiname(string titel)
        {
            var sauber = string.Concat(titel.Select(z => char.IsAsciiLetterOrDigit(z) || z is ' ' or '-' or '_' ? z : '-')).Trim(' ', '-');
            sauber = sauber.Length <= 60 ? sauber : sauber[..60].Trim();
            return sauber.Length == 0 ? "ki-bild" : sauber;
        }
    }
}
