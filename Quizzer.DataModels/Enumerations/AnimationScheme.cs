using System.ComponentModel;

namespace Quizzer.DataModels.Enumerations
{
    /// <summary>
    /// Der Animationsstil eines Designs: wie sich Beamer und Telefone bewegen und welche Farben die Effekte tragen.
    /// <para>
    /// <b>Werte nur anhaengen:</b> sie stehen als Zahl in der Datenbank und gehen so ans Telefon
    /// (<c>AnimationSchemes</c> in <c>JS/constants.js</c>). Ein neuer Wert zaehlt das Abgleichformat hoch
    /// (<c>SyncSnapshot.CurrentFormatVersion</c>).
    /// </para>
    /// </summary>
    public enum AnimationScheme
    {
        /// <summary>Der Auslieferungsstand - auch für ein Spiel ohne eigenes Design.</summary>
        [Description("Party")]
        Party = 0,

        [Description("Dark Fantasy")]
        DarkFantasy = 1,

        [Description("Neon")]
        Neon = 2,

        [Description("Elegant")]
        Elegant = 3,
    }
}
