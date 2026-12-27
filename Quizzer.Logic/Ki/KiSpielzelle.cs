using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Bilder;

namespace Quizzer.Logic.Ki
{
    /// <summary>Wie weit eine Zelle ist.</summary>
    public enum KiZellenstand
    {
        /// <summary>Noch keine Frage und keine Anfrage unterwegs.</summary>
        Offen,
        Entwirft,
        SuchtBilder,
        Fertig,

        /// <summary>Die KI hat nichts Brauchbares geliefert; <see cref="KiSpielzelle.Hinweis"/> sagt, warum.</summary>
        Leer,
    }

    /// <summary>Ein geladenes Bild an seiner Stelle der Frage.</summary>
    public sealed record GesetztesBild(Bildplatz Platz, Bildtreffer Treffer, string Datei);

    /// <summary>Eine Zelle des entstehenden Spiels: was sie werden soll und was schon da ist (M80).</summary>
    public sealed class KiSpielzelle(KiZellenplan plan)
    {
        /// <summary>Nach jeder Änderung, damit die Vorschau mitgeht.</summary>
        public event Action? Geaendert;

        /// <summary>Bei geändertem Auftrag bekommt eine fertige Zelle neue Punkte und behält ihre Frage.</summary>
        public KiZellenplan Plan
        {
            get => plan;
            set
            {
                plan = value;
                Geaendert?.Invoke();
            }
        }

        public KiZellenstand Stand { get; private set; }

        /// <summary>Warum die Zelle leer ist, oder was an der Frage fehlt.</summary>
        public string Hinweis { get; private set; } = string.Empty;

        public QuestionBase? Frage { get; private set; }

        public KiFrageEntwurf? Entwurf { get; private set; }

        public IReadOnlyList<GesetztesBild> Bilder { get; private set; } = [];

        internal void Beginne() => Setze(KiZellenstand.Entwirft, string.Empty);

        internal void Entworfen(QuestionBase frage, KiFrageEntwurf entwurf, bool suchtBilder)
        {
            (Frage, Entwurf, Bilder) = (frage, entwurf, []);
            Setze(suchtBilder ? KiZellenstand.SuchtBilder : KiZellenstand.Fertig, string.Empty);
        }

        internal void Fertig(IReadOnlyList<GesetztesBild> bilder, string hinweis)
        {
            Bilder = bilder;
            Setze(KiZellenstand.Fertig, hinweis);
        }

        /// <summary>Ohne Grund ist die Zelle wieder offen, mit Grund leer geblieben.</summary>
        public void Leere(string grund = "")
        {
            (Frage, Entwurf, Bilder) = (null, null, []);
            Setze(grund.Length == 0 ? KiZellenstand.Offen : KiZellenstand.Leer, grund);
        }

        /// <summary>Merkt sich den Inhalt. Der Rückgabewert stellt ihn wieder her - wenn für eine verworfene Frage keine neue kommt.</summary>
        public Action Sichere()
        {
            var (frage, entwurf, bilder, stand, hinweis) = (Frage, Entwurf, Bilder, Stand, Hinweis);

            return () =>
            {
                (Frage, Entwurf, Bilder) = (frage, entwurf, bilder);
                Setze(stand, hinweis);
            };
        }

        private void Setze(KiZellenstand stand, string hinweis)
        {
            (Stand, Hinweis) = (stand, hinweis);
            Geaendert?.Invoke();
        }
    }
}
