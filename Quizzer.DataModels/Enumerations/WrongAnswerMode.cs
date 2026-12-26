namespace Quizzer.DataModels.Enumerations
{
    /// <summary>Was eine falsche Antwort kostet. Die Werte stehen als Zahl in der Datenbank - neue nur anhängen.</summary>
    public enum WrongAnswerMode
    {
        /// <summary>Die Minuspunkte der Zelle.</summary>
        MinusPoints = 0,

        /// <summary>
        /// Eine Sperre: bei Buzzerfragen für den nächsten Schritt, bei Fragen, die alle zugleich beantworten, für die nächste Frage.
        /// </summary>
        Lockout = 1,

        /// <summary>Wie <see cref="Lockout"/>, aber nur bei Buzzerfragen - in die nächste Frage geht keine Sperre mit.</summary>
        LockoutBuzzerOnly = 2,
    }
}
