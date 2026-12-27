using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Was der Spielleiter für ein ganzes Spiel vorgibt (M80): Themen, Reihen und wie es werden soll.</summary>
    public sealed class KiSpielEingaben : UcViewModelBase
    {
        /// <summary>Ein Fragetyp zum Ankreuzen.</summary>
        public sealed class Typwahl(QuestionTypeProfile profil, Action geaendert) : UcViewModelBase
        {
            public QuestionType Typ => profil.Typ;

            public string Name => profil.DisplayName;

            public string Erklaerung => profil.HelpText;

            public bool Gewaehlt
            {
                get => field;
                set
                {
                    field = value;
                    OnPropertyChanged();
                    geaendert();
                }
            } = true;
        }

        public sealed record Niveauwahl(KiNiveau Wert, string Name);

        /// <summary>Nach jeder Änderung: die Vorschau zeigt den Plan mit.</summary>
        public event Action? Geaendert;

        public KiSpielEingaben()
            => Typen = [.. QuestionTypeProfiles.All.Where(p => p.KiCanDraft).Select(p => new Typwahl(p, () => Geaendert?.Invoke()))];

        public IReadOnlyList<Typwahl> Typen { get; }

        public IReadOnlyList<Niveauwahl> Niveaus { get; } =
        [
            new(KiNiveau.Leicht, "leicht - für einen lockeren Abend"),
            new(KiNiveau.Gemischt, "gemischt - oben leicht, unten schwer"),
            new(KiNiveau.Schwer, "schwer - für Quizerfahrene"),
        ];

        public string Name { get => field; set => Setze(ref field, value ?? string.Empty); } = $"Quizabend {DateTime.Today:dd.MM.yyyy}";

        /// <summary>Je Zeile ein Thema, nach einem Doppelpunkt der Hinweis an die KI.</summary>
        public string Themen { get => field; set => Setze(ref field, value ?? string.Empty); } = string.Empty;

        public int Reihen { get => field; set => Setze(ref field, value); } = 5;

        public int Punkteschritt { get => field; set => Setze(ref field, value); } = 100;

        public KiNiveau Niveau { get => field; set => Setze(ref field, value); } = KiNiveau.Gemischt;

        public string Wuensche { get => field; set => Setze(ref field, value ?? string.Empty); } = string.Empty;

        public bool Bilder { get => field; set => Setze(ref field, value); } = true;

        public KiSpielauftrag Auftrag => new(Name.Trim(), KiSpielplan.LiesThemen(Themen), Reihen)
        {
            Punkteschritt = Punkteschritt,
            Niveau = Niveau,
            Typen = [.. Typen.Where(t => t.Gewaehlt).Select(t => t.Typ)],
            Bilder = Bilder,
            Wuensche = Wuensche.Trim(),
        };

        private void Setze<T>(ref T feld, T wert, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(feld, wert))
                return;

            feld = wert;
            OnPropertyChanged(name);
            Geaendert?.Invoke();
        }
    }
}
