using Quizzer.DataModels.Enumerations;
using Quizzer.Extentions;

namespace Quizzer.Views
{
    /// <summary>Ein wählbarer Animationsstil im Design-Fenster: Name und ein Satz, was man bekommt.</summary>
    public sealed record AnimationSchemeOption(AnimationScheme Schema)
    {
        public string Name => Schema.DescriptionOrString();

        public string Beschreibung => Schema switch
        {
            AnimationScheme.Party => "Bunt und verspielt: alles springt federnd herein, hinter dem Sieger dreht sich ein Strahlenkranz.",
            AnimationScheme.DarkFantasy => "Düster und schwer: alles tritt langsam aus dem Schatten, der Sieger erscheint in Feuerschein und Lichtsäulen, der Buzzer am Handy ist ein glühender Runenkreis.",
            AnimationScheme.Neon => "Schnell und grell: Leuchtröhren in Cyan und Magenta schalten sich flackernd ein, hinter dem Sieger laufen Leuchtrahmen.",
            AnimationScheme.Elegant => "Ruhig und edel: Gold auf Nachtblau, alles blendet sanft ein, ein Scheinwerfer findet den Sieger.",
            AnimationScheme.ShadowRift => "Bedrohlich und plötzlich: alles bricht aus dem Dunkel hervor, hinter dem Sieger reißt ein glühender Spalt auf, am Handy lodert der Buzzer im Schattenring.",
            AnimationScheme.StarCathedral => "Feierlich und schwer: alles setzt sich wie ein Siegel, vor dem Sieger öffnet sich ein Tor und gibt Fensterrose und Lichtstrahlen frei, am Handy dreht sich die Rose um den Buzzer.",
            _ => string.Empty,
        };
    }
}
