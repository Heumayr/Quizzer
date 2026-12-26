using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;

namespace Quizzer.DataModels.Enumerations
{
    /// <summary>
    /// Schwierigkeitsgrad einer Frage (Stufe 0–15).
    /// Der ganzzahlige Wert fließt direkt in die Punkteberechnung ein:
    /// <c>Points * (DifficultyMultiplier * (int)Difficulty + 1) + DifficultyAddition * (int)Difficulty</c>.
    /// </summary>
    public enum Difficulty
    {
        [Description("Stufe 0")]
        Level0 = 0,

        [Description("Stufe 1")]
        Level1 = 1,

        [Description("Stufe 2")]
        Level2 = 2,

        [Description("Stufe 3")]
        Level3 = 3,

        [Description("Stufe 4")]
        Level4 = 4,

        [Description("Stufe 5")]
        Level5 = 5,

        [Description("Stufe 6")]
        Level6 = 6,

        [Description("Stufe 7")]
        Level7 = 7,

        [Description("Stufe 8")]
        Level8 = 8,

        [Description("Stufe 9")]
        Level9 = 9,

        [Description("Stufe 10")]
        Level10 = 10,

        [Description("Stufe 11")]
        Level11 = 11,

        [Description("Stufe 12")]
        Level12 = 12,

        [Description("Stufe 13")]
        Level13 = 13,

        [Description("Stufe 14")]
        Level14 = 14,

        [Description("Stufe 15")]
        Level15 = 15
    }
}