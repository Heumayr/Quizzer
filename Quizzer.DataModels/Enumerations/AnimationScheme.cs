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
        [Description("Party")]
        Party = 0,

        /// <summary>Der Stil des mitgelieferten Designs (<c>GameTheme.ShippedAnimationScheme</c>).</summary>
        [Description("Dark Fantasy")]
        DarkFantasy = 1,

        [Description("Neon")]
        Neon = 2,

        [Description("Elegant")]
        Elegant = 3,

        [Description("Schattenriss")]
        ShadowRift = 4,

        [Description("Sternenkathedrale")]
        StarCathedral = 5,
    }
}
