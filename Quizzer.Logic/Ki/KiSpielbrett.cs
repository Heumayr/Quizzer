using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions.Spielaufbau;

namespace Quizzer.Logic.Ki
{
    /// <summary>
    /// Die Zellen des entstehenden Spiels, immer passend zum Auftrag (M80). Eine fertige Frage hängt an Thema und Reihe: ändert sich
    /// der Auftrag, wandert sie mit, und wer ein Thema streicht und wieder hinschreibt, bekommt seine Fragen zurück.
    /// </summary>
    public sealed class KiSpielbrett
    {
        private readonly Dictionary<(string Thema, int Reihe), KiSpielzelle> gemerkt = [];

        /// <summary>Spaltenweise von oben nach unten.</summary>
        public IReadOnlyList<KiSpielzelle> Zellen { get; private set; } = [];

        public int Fertig => Zellen.Count(z => z.Stand == KiZellenstand.Fertig);

        /// <summary>Wie viele Aufrufe der KI die leeren Zellen brauchen.</summary>
        public int Aufrufe => Zellen.Where(z => z.Frage == null).GroupBy(z => z.Plan.X).Sum(g => KiSpielplan.Aufrufe(g.Count()));

        /// <summary>Was ins Spiel kommt.</summary>
        public IReadOnlyList<(KiZellenplan Zelle, QuestionBase Frage)> Fragen
            => [.. Zellen.Where(z => z.Stand == KiZellenstand.Fertig).Select(z => (z.Plan, z.Frage!))];

        /// <summary>Stellt die Zellen auf einen geänderten Auftrag um. Nicht, während ein Lauf sie füllt.</summary>
        public void Passe(KiSpielauftrag auftrag)
        {
            Merke();
            Zellen = [.. KiSpielplan.Plane(auftrag).Select(Zelle)];
        }

        /// <summary>Kein Thema mehr, keine Zelle. Fertige Fragen bleiben gemerkt.</summary>
        public void Leere()
        {
            Merke();
            Zellen = [];
        }

        private void Merke()
        {
            foreach (var zelle in Zellen.Where(z => z.Frage != null))
                gemerkt[Stelle(zelle.Plan)] = zelle;
        }

        private KiSpielzelle Zelle(KiZellenplan plan)
        {
            if (!gemerkt.Remove(Stelle(plan), out var zelle))
                return new KiSpielzelle(plan);

            zelle.Plan = plan;
            return zelle;
        }

        private static (string, int) Stelle(KiZellenplan plan) => (plan.Thema.Titel.ToUpperInvariant(), plan.Y);
    }
}
