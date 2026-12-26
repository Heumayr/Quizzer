using Quizzer.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Server;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>
    /// „Aus Notizen vorbauen" (M77): Stichworte hinein, die fertige Frage steht im Editor - Typ, Stufen, Antworten, Auflösung,
    /// Punkte, Kategorie. Ein Entwurf ohne Auswahl dazwischen; für mehrere, Links und eigene Bilder gibt es den Dialog.
    /// </summary>
    public sealed partial class KiHilfe
    {
        [GeneratedRegex(@"https?://[^\s<>""]+")]
        private static partial Regex Link();

        private string notizen = string.Empty;
        private string vorbauStatus = string.Empty;
        private bool arbeitet;
        private CancellationTokenSource? abbruch;

        /// <summary>Die Stichworte. Sie bleiben nach dem Vorbauen stehen - ergänzen und noch einmal ist der übliche Weg.</summary>
        public string Notizen
        {
            get => notizen;
            set { notizen = value ?? string.Empty; OnPropertyChanged(); }
        }

        public bool BilderSuchen { get; set; } = true;

        public string VorbauStatus
        {
            get => vorbauStatus;
            private set { vorbauStatus = value; OnPropertyChanged(); OnPropertyChanged(nameof(VorbauStatusVisibility)); }
        }

        public Visibility VorbauStatusVisibility => VorbauStatus.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public bool Arbeitet
        {
            get => arbeitet;
            private set
            {
                arbeitet = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(AbbrechenVisibility));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public Visibility AbbrechenVisibility => Arbeitet ? Visibility.Visible : Visibility.Collapsed;

        public ICommand VorbauenCommand => field ??= new AsyncRelayCommand(
            _ => VorbauenAsync(), _ => !Arbeitet && editor.IstNeu && !string.IsNullOrWhiteSpace(Notizen));

        public ICommand VorbauAbbrechenCommand => field ??= new RelayCommand(_ => abbruch?.Cancel());

        internal async Task VorbauenAsync()
        {
            if (Question is not { } begonnen || !DarfErsetzen())
                return;

            var hatteInhalt = HatInhalt();

            using var quelle = abbruch = new CancellationTokenSource();
            Arbeitet = true;
            VorbauStatus = "Die KI baut die Frage - das dauert meist 20 Sekunden bis zwei Minuten …";

            try
            {
                var antwort = await FrageKi(NotizenAnfrage(), quelle.Token);

                if (antwort.Entwuerfe.Count == 0)
                {
                    VorbauStatus = string.Join(" ", antwort.Hinweise.Prepend("Die KI hat keine Frage geliefert. Etwas mehr Stichworte helfen meistens."));
                    return;
                }

                // Gespeichert oder gewechselt, während die KI arbeitete: der Entwurf darf nichts überschreiben.
                if (!ReferenceEquals(Question, begonnen) || !editor.IstNeu)
                {
                    VorbauStatus = "Im Editor steht inzwischen eine andere Frage - der Entwurf wurde nicht eingesetzt.";
                    return;
                }

                if (!hatteInhalt && !DarfErsetzen())
                {
                    VorbauStatus = "Entwurf verworfen.";
                    return;
                }

                Uebernimm([antwort.Entwuerfe[0]], [], KategorieFuer, antwort.Hinweise);
                VorbauStatus = $"Fertig{KiZugang.Rest(antwort.VerbleibendHeute)}. Passt etwas nicht, Stichworte ergänzen und noch einmal vorbauen.";
            }
            catch (OperationCanceledException)
            {
                VorbauStatus = "Abgebrochen.";
            }
            catch (Exception e) when (KiZugang.IstMeldung(e))
            {
                VorbauStatus = e.Message;
            }
            finally
            {
                abbruch = null;
                Arbeitet = false;
            }
        }

        /// <summary>
        /// Der Typ bleibt offen: im Editor steht nur der der letzten Frage. Wer einen will, schreibt ihn in die Notizen. Links darin
        /// werden gelesen. Aus einer Kachel geöffnet steht die Kategorie schon fest.
        /// </summary>
        internal KiEntwurfAnfrage NotizenAnfrage()
        {
            var kategorien = editor.EineFrage && editor.SelectedCategory != null
                ? []
                : editor.Categories.Select(k => k.Designation).Where(n => !string.IsNullOrWhiteSpace(n) && n.Length <= 200).Distinct().Take(KiEntwurfAnfrage.MaxKategorien).ToList();

            return new KiEntwurfAnfrage
            {
                Thema = Notizen.Trim(),
                AusNotizen = true,
                BilderSuchen = BilderSuchen,
                Links = Link().Matches(Notizen).Select(m => m.Value.TrimEnd('.', ',', ';', ')')).Distinct().Take(KiEntwurfAnfrage.MaxLinks).ToList(),
                Kategorien = kategorien,
                Vorauswahl = kategorien.Count > 0 && kategorien.Contains(editor.SelectedCategory?.Designation ?? string.Empty) ? editor.SelectedCategory!.Designation : null,
            };
        }

        private Guid KategorieFuer(KiFrageEntwurf entwurf)
            => editor.Categories.FirstOrDefault(k => string.Equals(k.Designation?.Trim(), entwurf.Kategorie?.Trim(), StringComparison.CurrentCultureIgnoreCase))?.Id
                ?? Question?.CategoryId ?? Guid.Empty;

        private bool HatInhalt()
            => !string.IsNullOrWhiteSpace(Question?.QuestionText)
                || editor.Zeileneditor is { } maske && (maske.Zeilen.Any(z => !string.IsNullOrWhiteSpace(z.Text) || z.HatMedium) || maske.Abschluss?.Beruehrt == true);

        /// <summary>Fragt, bevor ein Entwurf ersetzt, was im Editor steht oder noch wartet.</summary>
        private bool DarfErsetzen()
        {
            if (!HatInhalt() && Wartend == 0)
                return true;

            return UserPrompt.Confirm(
                (HatInhalt() ? "Im Editor steht schon etwas. Der Entwurf der KI ersetzt es." : "Der Entwurf der KI ersetzt die Frage im Editor.")
                    + (Wartend > 0 ? $"\n\nAuch {(Wartend == 1 ? "ein wartender Entwurf geht" : $"{Wartend} wartende Entwürfe gehen")} dabei verloren." : string.Empty)
                    + "\n\nErsetzen?",
                "Mit KI vorbauen");
        }

        /// <summary>Der Editor schließt.</summary>
        internal void Beende()
        {
            abbruch?.Cancel();
            Bilder.Verwirf();
        }
    }
}
