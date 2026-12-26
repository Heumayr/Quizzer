using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sonderregeln;

namespace Quizzer.DataModels.Questions.Sperre
{
    /// <summary>Wie lange eine falsche Antwort an einer Zelle sperrt.</summary>
    public enum Sperrdauer
    {
        /// <summary>Gar nicht.</summary>
        Keine,

        /// <summary>Buzzerfrage: für den nächsten Schritt, ohne weitere Schritte also bis zum Ende der Frage.</summary>
        NaechsterSchritt,

        /// <summary>Alle antworten zugleich: hier gibt es keinen zweiten Versuch, also setzt man die nächste Frage aus.</summary>
        NaechsteFrage,
    }

    /// <summary>
    /// Der Spielmodus „Sperre statt Minuspunkte": welche Zelle wie sperrt. Der Ablauf am Fragefenster fragt nur hier.
    /// </summary>
    public static class Sperrmodus
    {
        /// <summary>Ob „falsch" in diesem Spiel sperrt, statt Minuspunkte zu kosten.</summary>
        public static bool Gilt(Game? spiel) => spiel is { WrongAnswerMode: not WrongAnswerMode.MinusPoints };

        /// <param name="layout">Was für diese Frage auf den Telefonen liegt - eine Teamregel kann es ändern.</param>
        public static Sperrdauer Dauer(Game? spiel, GameGridCoordinate? zelle, QuestionBase? frage, BuzzerControlsLayout layout)
        {
            // Minispiel und „Top 10" führen ihre Runde selbst: dort liegt niemand falsch, oder er scheidet ohnehin aus.
            if (!Gilt(spiel) || zelle == null || frage == null || QuestionTypeProfiles.For(frage.Typ).HasOwnFlow)
                return Sperrdauer.Keine;

            if (layout == BuzzerControlsLayout.Buzzer)
                return Sperrdauer.NaechsterSchritt;

            return spiel!.WrongAnswerMode == WrongAnswerMode.Lockout && (zelle.SpecialRule == CellSpecialRule.None || IstTeamregel(zelle))
                ? Sperrdauer.NaechsteFrage
                : Sperrdauer.Keine; // Sonderregeln bestrafen selbst: Einsatz, Gebot, Kopfgeld.
        }

        /// <summary>
        /// Ob eine aus der vorigen Frage mitgebrachte Sperre hier abgesessen wird. An Minispielen, „Top 10" und Zellen mit Regel
        /// nicht - dort bestimmt die Zelle, wer antwortet, und eine Sperre machte die Regel unspielbar. Sie wartet dann.
        /// </summary>
        public static bool NimmtSperreAuf(Game? spiel, GameGridCoordinate? zelle, QuestionBase? frage)
            => Gilt(spiel) && zelle is { SpecialRule: CellSpecialRule.None } && frage != null && !QuestionTypeProfiles.For(frage.Typ).HasOwnFlow;

        /// <summary>An einer Teamregel antwortet das Team als Ganzes - falsch liegt dann das Team.</summary>
        public static bool IstTeamregel(GameGridCoordinate zelle)
            => SpecialRuleProfiles.All.FirstOrDefault(p => p.Rule == zelle.SpecialRule)?.IstTeamregel == true;
    }
}
