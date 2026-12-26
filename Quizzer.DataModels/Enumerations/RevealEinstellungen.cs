namespace Quizzer.DataModels.Enumerations
{
    /// <summary>Wie schnell eine Aufdeckfrage ihr Bild freigibt. Die Zahlen stehen in <c>RevealQuestion.OptionsJson</c> - nur anfügen.</summary>
    public enum RevealCurve
    {
        /// <summary>Jeder Schritt gibt gleich viel frei.</summary>
        Even = 0,

        /// <summary>Lange kaum etwas, am Ende große Sprünge.</summary>
        SlowStart = 1,

        /// <summary>Der erste Schritt gibt viel frei, danach kommen nur noch Feinheiten.</summary>
        FastStart = 2,

        /// <summary>Je Schritt ein eigener Wert.</summary>
        Custom = 3,
    }

    /// <summary>Was bei „Aufdecken" über den Flächen liegt.</summary>
    public enum RevealCover
    {
        Black = 0,
        Pixelate = 1,
        Blur = 2,
    }

    /// <summary>In welcher Farbe das Bild bis zur Auflösung erscheint.</summary>
    public enum RevealTint
    {
        None = 0,
        Gray = 1,
        Inverted = 2,
    }

    /// <summary>In welcher Reihenfolge erzeugte Kacheln fallen.</summary>
    public enum RevealTileOrder
    {
        Random = 0,
        OutsideIn = 1,
        InsideOut = 2,
        RowByRow = 3,
    }
}
