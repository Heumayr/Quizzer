using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Server;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>
    /// Entwürfe von der KI (M31, 2026-10-23; Claude Code auf diesem Rechner seit M71). Der Dialog liefert Entwürfe, der
    /// <see cref="KiEntwurfUebersetzer"/> baut daraus Fragen - <b>ungespeichert</b>: die erste
    /// steht danach in diesem Editor, die übrigen kommen mit „Speichern und nächste" dran.
    /// <para>
    /// Nur für eine neue Frage: eine bestehende zu überschreiben wäre ein stiller Verlust.
    /// </para>
    /// </summary>
    public sealed partial class KiHilfe : UcViewModelBase
    {
        private readonly IKiEditor editor;

        internal KiHilfe(IKiEditor editor)
        {
            this.editor = editor;
            Bilder = new Bildvorschlaege(editor);
        }

        /// <summary>Der Weg zur KI. Tests setzen eine eigene Quelle ein.</summary>
        internal Func<KiEntwurfAnfrage, CancellationToken, Task<KiEntwurfAntwort>> FrageKi { get; set; } = KiZugang.EntwurfAsync;

        /// <summary>Gesuchte Bilder zur Frage im Editor (M77).</summary>
        public Bildvorschlaege Bilder { get; }

        private QuestionBase? Question => editor.Question;

        public Visibility KiVisibility
            => editor.IstNeu && KiZugang.Moeglich ? Visibility.Visible : Visibility.Collapsed;

        private bool kiPruefungSichtbar;

        /// <summary>Der Haken „Fakten geprüft" - nur bei einer Frage, die als KI-Entwurf entstand (M32).</summary>
        public Visibility KiPruefungVisibility => kiPruefungSichtbar ? Visibility.Visible : Visibility.Collapsed;

        public bool FaktenGeprueft
        {
            get => Question?.KiUngeprueft == false;
            set
            {
                if (Question == null)
                    return;

                Question.KiUngeprueft = !value;
                OnPropertyChanged();
            }
        }

        /// <summary>Beim Laden einer Frage: der Haken bleibt sichtbar, auch nachdem er gesetzt wurde.</summary>
        internal void MeldeKiPruefung()
        {
            kiPruefungSichtbar = Question?.KiUngeprueft == true;
            OnPropertyChanged(nameof(KiPruefungVisibility));
            OnPropertyChanged(nameof(FaktenGeprueft));
        }

        private string kiHinweis = string.Empty;

        /// <summary>Was beim Übernehmen auffiel - steht im Kopf, bis die nächste Frage kommt.</summary>
        public string KiHinweis
        {
            get => kiHinweis;
            private set
            {
                kiHinweis = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(KiHinweisVisibility));
            }
        }

        public Visibility KiHinweisVisibility => string.IsNullOrWhiteSpace(KiHinweis) ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>„Falsche Antworten vorschlagen" - bei jeder Multiple-Choice-Frage, auch einer gespeicherten (M32).</summary>
        public Visibility AblenkerVisibility
            => Question?.Typ == DataModels.Enumerations.QuestionType.MultipleChoice && KiZugang.Moeglich
                ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>So viele Antworten soll eine Frage nach dem Vorschlag haben.</summary>
        internal const int AntwortenZiel = 4;

        private AsyncRelayCommand? ablenkerCommand;

        /// <summary>
        /// Holt nur die falschen Antworten von der KI (M32): Frage und richtige Antwort bleiben, wie
        /// sie sind; ergänzt wird bis vier Antworten, mindestens eine. Kostet einen Aufruf des Limits.
        /// </summary>
        public ICommand AblenkerCommand => ablenkerCommand ??= new AsyncRelayCommand(async _ =>
        {
            if (Question == null || editor.Zeileneditor is not { } maske)
                return;

            var belegt = maske.Zeilen.Where(z => !string.IsNullOrWhiteSpace(z.Text)).ToList();
            var richtige = belegt.Where(z => z.IstRichtig).Select(z => z.Text.Trim()).ToList();
            var falsche = belegt.Where(z => !z.IstRichtig).Select(z => z.Text.Trim()).ToList();

            if (string.IsNullOrWhiteSpace(Question.QuestionText) || richtige.Count == 0)
            {
                UserPrompt.Inform("Erst den Fragetext und die richtige Antwort eintragen und anhaken - dazu passend schlägt die KI falsche vor.", "Falsche Antworten");
                return;
            }

            var anzahl = Math.Max(1, AntwortenZiel - belegt.Count);
            var anfrage = AblenkerAnfrage(Question.QuestionText, richtige, falsche, anzahl);

            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                var antwort = await FrageKi(anfrage, CancellationToken.None);
                var vorschlaege = NeueAblenker(antwort.Entwuerfe, richtige.Concat(falsche), anzahl);

                if (vorschlaege.Count == 0)
                {
                    KiHinweis = "Die KI hat keine neuen falschen Antworten geliefert. Noch einmal versuchen oder selbst ergänzen.";
                    return;
                }

                foreach (var text in vorschlaege)
                {
                    var frei = maske.Zeilen.FirstOrDefault(z => string.IsNullOrWhiteSpace(z.Text));
                    if (frei == null)
                    {
                        maske.AddRowCommand.Execute(null);
                        frei = maske.Zeilen[^1];
                    }

                    frei.Text = text;
                    frei.IstRichtig = false;
                }

                // Eine „falsche" Antwort, die in Wahrheit stimmt, ist ein Faktenfehler wie jeder andere.
                Question.KiUngeprueft = true;
                MeldeKiPruefung();
                KiHinweis = $"{vorschlaege.Count} falsche Antwort(en) von der KI ergänzt - bitte prüfen, dass keine davon doch stimmt{KiZugang.Rest(antwort.VerbleibendHeute)}.";
                editor.Revalidate();
            }
            catch (Exception e) when (KiZugang.IstMeldung(e))
            {
                UserPrompt.Inform(e.Message, "Falsche Antworten");
            }
            finally
            {
                System.Windows.Input.Mouse.OverrideCursor = null;
            }
        });

        /// <summary>Die Anfrage für Ablenker - eigene Methode, damit sie ohne Server prüfbar ist.</summary>
        internal static KiEntwurfAnfrage AblenkerAnfrage(string fragetext, IReadOnlyList<string> richtige, IReadOnlyList<string> falsche, int anzahl) => new()
        {
            Thema = Bezeichnung.AusFragetext(fragetext, 200),
            Typ = DataModels.Enumerations.QuestionType.MultipleChoice,
            Anzahl = 1,
            Text = $"Frage: {fragetext}\nRichtige Antwort(en): {string.Join("; ", richtige)}"
                + (falsche.Count > 0 ? $"\nSchon vorhandene falsche Antworten: {string.Join("; ", falsche)}" : string.Empty),
            Wuensche = $"Behalte genau diese Frage und die richtigen Antworten. Liefere zusätzlich {anzahl} neue, plausible, aber eindeutig falsche Antworten im Stil der vorhandenen.",
        };

        /// <summary>Die falschen Antworten des Entwurfs, die es noch nicht gibt - höchstens so viele wie bestellt.</summary>
        internal static List<string> NeueAblenker(IEnumerable<KiFrageEntwurf> entwuerfe, IEnumerable<string> vorhanden, int anzahl)
        {
            var bekannt = new HashSet<string>(vorhanden.Select(t => t.Trim()), StringComparer.CurrentCultureIgnoreCase);

            return entwuerfe
                .SelectMany(e => e.Zeilen)
                .Where(z => !z.Richtig && !string.IsNullOrWhiteSpace(z.Text))
                .Select(z => z.Text.Trim())
                .Where(bekannt.Add)
                .Take(anzahl)
                .ToList();
        }

        /// <summary>KI-Entwürfe, die nach der aktuellen Frage drankommen.</summary>
        private readonly Queue<Entwurf> warteschlange = new();

        /// <summary>Eine gebaute Frage und wo sie noch ein Bild bekommt.</summary>
        private sealed record Entwurf(QuestionBase Frage, IReadOnlyList<Bildplatz> Bildplaetze);

        private IReadOnlyList<Bildplatz> offenePlaetze = [];

        internal int Wartend => warteschlange.Count;

        /// <summary>Der nächste wartende Entwurf; <c>null</c> ohne.</summary>
        internal QuestionBase? Naechster()
        {
            if (!warteschlange.TryDequeue(out var entwurf))
                return null;

            offenePlaetze = entwurf.Bildplaetze;
            return entwurf.Frage;
        }

        /// <summary>Der Kopf nach „Speichern und nächste" - bei einem Entwurf mit der Bitte zu prüfen, sonst leer.</summary>
        internal void MeldeNaechste(bool ausKi)
        {
            KiHinweis = ausKi
                ? "KI-Entwurf - Fakten bitte prüfen, dann speichern." + (Wartend > 0 ? $" Danach noch {Wartend}." : string.Empty)
                : string.Empty;

            SucheOffeneBilder();
        }

        /// <summary>Sucht die Bilder des Entwurfs, der jetzt im Editor steht. Die Frage ist schon zu sehen, die Bilder kommen nach.</summary>
        private void SucheOffeneBilder()
        {
            var plaetze = offenePlaetze;
            offenePlaetze = [];

            if (plaetze.Count > 0)
                Bildlauf = Bilder.ZeigeAsync(plaetze);
        }

        /// <summary>Die laufende Bildersuche - Tests warten darauf.</summary>
        internal Task Bildlauf { get; private set; } = Task.CompletedTask;

        /// <summary>Eine andere Frage steht im Editor: welche Knöpfe gelten und ob der Haken dasteht.</summary>
        internal void MeldeFrage()
        {
            OnPropertyChanged(nameof(KiVisibility));
            OnPropertyChanged(nameof(AblenkerVisibility));
            Bilder.Verwirf();
            MeldeKiPruefung();
        }

        private AsyncRelayCommand? kiCommand;

        public ICommand KiCommand => kiCommand ??= new AsyncRelayCommand(_ =>
        {
            if (Question == null || !editor.IstNeu || Arbeitet)
                return Task.CompletedTask;

            var fenster = new KiEntwurfView { Owner = editor.Window };

            if (fenster.ViewModel is { } dialog)
            {
                dialog.Vorgabe(Question.Typ, editor.SelectedCategory, editor.Categories, Question.Difficulty);
                fenster.ShowDialog();

                if (dialog.Gewaehlt.Count > 0 && DarfErsetzen())
                    Uebernimm(dialog.Gewaehlt, dialog.Bilder, _ => dialog.Kategorie?.Id ?? Question.CategoryId, []);
            }

            return Task.CompletedTask;
        });

        private void Uebernimm(
            IReadOnlyList<KiFrageEntwurf> entwuerfe, IReadOnlyList<KiBild> bilder, Func<KiFrageEntwurf, Guid> kategorie, IEnumerable<string> vonDerKi)
        {
            var dateien = new Dictionary<int, string?>();
            var hinweise = new List<string>(vonDerKi);
            var fragen = new List<Entwurf>();

            string? Bild(int index)
            {
                if (!dateien.TryGetValue(index, out var datei))
                    dateien[index] = datei = LegeBildAb(bilder, index, hinweise);

                return datei;
            }

            foreach (var entwurf in entwuerfe)
            {
                var ergebnis = KiEntwurfUebersetzer.Baue(entwurf, kategorie(entwurf), Bild, DateTime.Today);
                var name = Bezeichnung.AusFragetext(entwurf.Fragetext, 40);

                hinweise.AddRange(ergebnis.Hinweise.Select(h => $"„{name}“: {h}"));

                if (ergebnis.Frage is { } frage)
                {
                    // Ohne Id bleibt der Entwurf für den Editor eine neue Frage: Typ wählbar, noch einmal vorbauen, Besitzer beim Speichern.
                    frage.Id = Guid.Empty;
                    fragen.Add(new Entwurf(frage, ergebnis.Bildplaetze));
                }
            }

            if (fragen.Count == 0)
            {
                UserPrompt.Inform("Aus den Entwürfen ließ sich keine Frage bauen:\n\n" + string.Join("\n", hinweise), "KI-Entwurf");
                return;
            }

            warteschlange.Clear();

            if (editor.EineFrage && fragen.Count > 1)
                hinweise.Insert(0, $"Für die Kachel zählt nur der erste Entwurf - die übrigen {fragen.Count - 1} bitte über die Fragenliste anlegen.");
            else
                foreach (var frage in fragen.Skip(1))
                    warteschlange.Enqueue(frage);

            editor.ZeigeEntwurf(fragen[0].Frage);
            offenePlaetze = fragen[0].Bildplaetze;

            KiHinweis = "KI-Entwurf - Fakten bitte prüfen, dann speichern."
                + (warteschlange.Count > 0 ? $" Noch {warteschlange.Count} weitere: „Speichern und nächste“." : string.Empty)
                + (hinweise.Count > 0 ? "\n" + string.Join("\n", hinweise.Take(6)) : string.Empty);

            editor.WarteschlangeGeaendert();
            SucheOffeneBilder();
        }

        /// <summary>Schreibt ein mitgeschicktes Bild in den Ressourcenordner.</summary>
        private static string? LegeBildAb(IReadOnlyList<KiBild> bilder, int index, List<string> hinweise)
        {
            if (index < 0 || index >= bilder.Count)
                return null;

            var bild = bilder[index];

            try
            {
                return Bildablage.Lege(System.IO.Path.GetFileNameWithoutExtension(bild.Name), bild.MediaType, Convert.FromBase64String(bild.Base64));
            }
            catch (Exception e) when (Bildablage.IstMeldung(e))
            {
                hinweise.Add($"Bild „{bild.Name}“ ließ sich nicht ablegen: {e.Message}");
                return null;
            }
        }
    }
}
