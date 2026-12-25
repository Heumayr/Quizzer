using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Katalog;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.Fragenkatalog
{
    /// <summary>
    /// Mehrere Fragen auf einmal ändern: je Feld ein Haken, geändert wird nur, was angehakt ist. Das Fenster ist
    /// <see cref="SammelaenderungView"/>, geschrieben wird in <see cref="SammelaenderungSpeicher"/>.
    /// </summary>
    public sealed class SammelaenderungViewModel(Func<IReadOnlyCollection<QuestionBase>> auswahl, Func<Task> neuLaden) : UcViewModelBase
    {
        private const string Titel = "Auswahl ändern";

        private List<QuestionBase> fragen = [];

        /// <summary>Öffnet das Fenster und wartet; ersetzbar, damit ein Test ohne modales Fenster durchläuft.</summary>
        internal Action<SammelaenderungViewModel> Zeige { get; set; } = vm
            => new SammelaenderungView { DataContext = vm, Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) }.ShowDialog();

        /// <summary>Schließt das Fenster; setzt es selbst.</summary>
        internal Action? Schliesse { get; set; }

        public string Ueberschrift => fragen.Count == 1 ? "1 Frage ändern" : $"{fragen.Count} Fragen ändern";

        public IReadOnlyList<Category> Kategorien { get; private set; } = [];

        public Array Schwierigkeiten { get; } = Enum.GetValues<Difficulty>();

        private bool aendertKategorie, aendertPunkte, aendertMinuspunkte, aendertSchwierigkeit, aendertTeilen;
        private Category? kategorie;
        private string punkte = string.Empty, minuspunkte = string.Empty;
        private Difficulty schwierigkeit;
        private bool geteilt;

        public bool AendertKategorie { get => aendertKategorie; set => Setze(ref aendertKategorie, value); }

        public bool AendertPunkte { get => aendertPunkte; set => Setze(ref aendertPunkte, value); }

        public bool AendertMinuspunkte { get => aendertMinuspunkte; set => Setze(ref aendertMinuspunkte, value); }

        public bool AendertSchwierigkeit { get => aendertSchwierigkeit; set => Setze(ref aendertSchwierigkeit, value); }

        public bool AendertTeilen { get => aendertTeilen; set => Setze(ref aendertTeilen, value); }

        public Category? Kategorie { get => kategorie; set => Setze(ref kategorie, value); }

        /// <summary>Text statt Zahl: eine ungültige Eingabe käme sonst nicht an, und es gälte still der alte Wert.</summary>
        public string Punkte { get => punkte; set => Setze(ref punkte, value ?? string.Empty); }

        public string Minuspunkte { get => minuspunkte; set => Setze(ref minuspunkte, value ?? string.Empty); }

        public Difficulty Schwierigkeit { get => schwierigkeit; set => Setze(ref schwierigkeit, value); }

        public bool Geteilt { get => geteilt; set => Setze(ref geteilt, value); }

        /// <summary>Was noch fehlt, sonst leer.</summary>
        public string Hinweis
            => AendertKategorie && Kategorie == null ? "Bitte eine Kategorie wählen."
             : AendertPunkte && Zahl(Punkte) == null ? "Bei den Punkten gehört eine ganze Zahl ab 0 hinein."
             : AendertMinuspunkte && Zahl(Minuspunkte) == null ? "Bei den Minuspunkten gehört eine ganze Zahl ab 0 hinein."
             : Aenderung.IstLeer ? "Haken Sie an, was sich ändern soll."
             : string.Empty;

        public bool KannUebernehmen => Hinweis.Length == 0;

        private Sammelaenderung Aenderung => new(
            AendertKategorie ? Kategorie?.Id : null,
            AendertPunkte ? Zahl(Punkte) : null,
            AendertMinuspunkte ? Zahl(Minuspunkte) : null,
            AendertSchwierigkeit ? Schwierigkeit : null,
            AendertTeilen ? Geteilt : null);

        private AsyncRelayCommand? oeffnenCommand;
        public ICommand OeffnenCommand => oeffnenCommand ??= new AsyncRelayCommand(_ => OeffnenAsync());

        private AsyncRelayCommand? uebernehmenCommand;
        public ICommand UebernehmenCommand => uebernehmenCommand ??= new AsyncRelayCommand(_ => UebernehmenAsync(), _ => KannUebernehmen);

        private RelayCommand? abbrechenCommand;
        public ICommand AbbrechenCommand => abbrechenCommand ??= new RelayCommand(_ => Schliesse?.Invoke());

        private async Task OeffnenAsync()
        {
            fragen = auswahl().ToList();

            if (fragen.Count == 0)
            {
                UserPrompt.Inform("Bitte zuerst Fragen auswählen. Mehrere wählen Sie mit gedrückter Strg- oder Umschalttaste.", Titel);
                return;
            }

            using (var ctrl = new CategoriesController())
                Kategorien = (await ctrl.GetAllAsync()).OrderBy(k => k.Designation, StringComparer.CurrentCultureIgnoreCase).ToList();

            BelegeVor();
            Zeige(this);
        }

        /// <summary>Kein Haken gesetzt; die Felder zeigen, was alle ausgewählten Fragen gemeinsam haben.</summary>
        private void BelegeVor()
        {
            aendertKategorie = aendertPunkte = aendertMinuspunkte = aendertSchwierigkeit = aendertTeilen = false;

            kategorie = Gemeinsam(q => q.CategoryId) is { } id ? Kategorien.FirstOrDefault(k => k.Id == id) : null;
            punkte = Gemeinsam(q => q.Points)?.ToString() ?? string.Empty;
            minuspunkte = Gemeinsam(q => q.MinusPoints)?.ToString() ?? string.Empty;
            schwierigkeit = Gemeinsam(q => q.Difficulty) ?? Difficulty.Level1;
            geteilt = Gemeinsam(q => q.IsShared) ?? true;

            OnPropertyChanged(string.Empty);
        }

        private T? Gemeinsam<T>(Func<QuestionBase, T> feld) where T : struct
        {
            var werte = fragen.Select(feld).Distinct().Take(2).ToList();

            return werte.Count == 1 ? werte[0] : null;
        }

        private async Task UebernehmenAsync()
        {
            if (!KannUebernehmen)
                return;

            var ergebnis = await SammelaenderungSpeicher.ApplyAsync(fragen.Select(q => q.Id).ToList(), Aenderung, Schreibrecht.Mitglied);

            Schliesse?.Invoke();
            await neuLaden();

            if (ergebnis.Fremd > 0)
                UserPrompt.Inform($"{ergebnis.Geaendert} geändert. {ergebnis.Fremd} gehören anderen Spielleitern und blieben, wie sie sind.", Titel);
        }

        private static int? Zahl(string text) => int.TryParse(text.Trim(), out var zahl) && zahl >= 0 ? zahl : null;

        private void Setze<T>(ref T feld, T wert, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(feld, wert))
                return;

            feld = wert;
            OnPropertyChanged(name);
            OnPropertyChanged(nameof(Hinweis));
            OnPropertyChanged(nameof(KannUebernehmen));
        }
    }
}
