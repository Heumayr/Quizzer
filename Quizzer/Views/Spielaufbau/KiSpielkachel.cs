using Quizzer.Base;
using Quizzer.DataModels.Questions;
using Quizzer.Logic.Ki;
using Quizzer.Views.QuestionTypes;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Ein Thema mit seinen Zellen, wie es am Spielfeld stehen wird.</summary>
    public sealed record KiSpielspalte(string Thema, string Hinweis, IReadOnlyList<KiSpielkachel> Kacheln);

    /// <summary>Eine Zelle des entstehenden Spiels in der Vorschau (M80). Geht mit, während die KI und die Bildersuche daran arbeiten.</summary>
    public sealed class KiSpielkachel : UcViewModelBase
    {
        /// <summary>Ein Bild der Frage samt Nachweis.</summary>
        public sealed record Bildanzeige(ImageSource? Bild, string Titel);

        private const int Kachelbreite = 96;
        private const int Anzeigebreite = 260;

        private readonly KiSpielbildablage ablage;

        internal KiSpielkachel(KiSpielzelle zelle, KiSpielbildablage ablage, Action geaendert)
        {
            Zelle = zelle;
            this.ablage = ablage;
            zelle.Geaendert += () =>
            {
                Vorschau = zelle.Bilder.Count == 0 ? null : Bildlader.Lade(ablage.Pfad(zelle.Bilder[0].Datei), breite: Kachelbreite);
                OnPropertyChanged(string.Empty);
                geaendert();
            };
        }

        internal KiSpielzelle Zelle { get; }

        public bool IstGewaehlt { get => field; internal set { field = value; OnPropertyChanged(); } }

        public ImageSource? Vorschau { get; private set; }

        public Visibility VorschauVisibility => Vorschau == null ? Visibility.Collapsed : Visibility.Visible;

        public string Kopf => $"{Zelle.Plan.Reihe.Punkte} · {Typname}";

        private string Typname => (Zelle.Frage?.Typ ?? Zelle.Plan.Reihe.Typ) is { } typ ? QuestionTypeProfiles.For(typ).DisplayName : "Typ nach Wahl";

        public string Titel => Zelle.Frage?.Designation ?? string.Empty;

        public string Stand => Zelle.Stand switch
        {
            KiZellenstand.Entwirft => "KI schreibt …",
            KiZellenstand.SuchtBilder => "sucht Bilder …",
            KiZellenstand.Leer => "! leer geblieben",
            KiZellenstand.Fertig => Zelle.Bilder.Count switch { 0 => "fertig", 1 => "fertig · 1 Bild", var n => $"fertig · {n} Bilder" },
            _ => "noch leer",
        };

        // ---- Einzelheiten der gewählten Kachel ----

        public string Ort => $"{Zelle.Plan.Thema.Titel} · Reihe {Zelle.Plan.Reihe.Nummer} · {Zelle.Plan.Reihe.Punkte} Punkte · {Typname}";

        public string Fragetext => Zelle.Frage?.QuestionText ?? string.Empty;

        public string Inhalt => Zelle.Entwurf == null ? string.Empty : new KiEntwurfViewModel.Vorschlag(Zelle.Entwurf).Inhalt;

        /// <summary>Warum hier nichts steht, oder was fehlt.</summary>
        public string Hinweis => Zelle.Hinweis;

        public Visibility HinweisVisibility => Zelle.Hinweis.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Quellen und Bildnachweise; ihre Links werden Knöpfe.</summary>
        public string Notizen => Zelle.Frage?.Notes ?? string.Empty;

        public IReadOnlyList<Bildanzeige> Bilder
            => [.. Zelle.Bilder.Select(b => new Bildanzeige(Bildlader.Lade(ablage.Pfad(b.Datei), breite: Anzeigebreite), $"{b.Platz.Titel}: {b.Treffer.Nachweis}"))];
    }
}
