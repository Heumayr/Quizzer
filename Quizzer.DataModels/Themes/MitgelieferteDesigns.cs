using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.IO;

namespace Quizzer.DataModels.Themes
{
    /// <summary>
    /// Die fertigen Designs, die das Programm neben dem Grunddesign mitbringt (<c>Quizzer/Designs</c>).
    /// <para>
    /// <b>Sie werden kopiert, nicht verlinkt.</b> Nach dem Hinzufügen ist es ein Design wie jedes andere: Texturen im
    /// Datenordner, austauschbar, und Abgleich und Export nehmen es ohne Sonderweg mit.
    /// </para>
    /// </summary>
    public static class MitgelieferteDesigns
    {
        /// <param name="Ordner">Unterordner von <see cref="Settings.DesignsRoot"/> und zugleich der Design-Ordner unter <c>Themes</c>.</param>
        public sealed record Vorlage(string Name, string Ordner, AnimationScheme Schema, string Notiz)
        {
            public GameTheme AlsDesign() => new()
            {
                Id = Guid.NewGuid(),
                Designation = Name,
                FolderName = Ordner,
                AnimationScheme = Schema,
                Notes = Notiz,
            };
        }

        public static IReadOnlyList<Vorlage> Alle { get; } =
        [
            new("Schattenriss", "Schattenriss", AnimationScheme.ShadowRift,
                "Schwarzer Stein, Runen und Risse aus rotem Licht."),
            new("Sternenkathedrale", "Sternenkathedrale", AnimationScheme.StarCathedral,
                "Dunkler Marmor, Gold und Kerzenlicht unter einer Fensterrose."),
        ];

        /// <summary>Die Vorlagen, zu denen es noch kein Design gibt - erkannt am Ordner, denn der Name ist frei änderbar.</summary>
        public static IReadOnlyList<Vorlage> Fehlende(IEnumerable<GameTheme> vorhandene)
        {
            var ordner = vorhandene.Select(d => d.FolderName).ToHashSet(StringComparer.OrdinalIgnoreCase);

            return Alle.Where(v => !ordner.Contains(v.Ordner)).ToList();
        }

        /// <summary>
        /// Kopiert die Texturen in den Design-Ordner. Was dort schon liegt, bleibt: der Ordner eines entfernten Designs
        /// bleibt stehen, und darin können eigene Bilder des Spielleiters sein.
        /// </summary>
        public static void KopiereTexturen(Vorlage vorlage)
        {
            var ziel = ThemeAssets.FolderOf(vorlage.Ordner);

            Directory.CreateDirectory(ziel);

            foreach (var textur in ThemeAssets.Texturen)
            {
                var datei = Path.Combine(ziel, textur.Dateiname);

                if (!File.Exists(datei))
                    File.Copy(Path.Combine(Settings.DesignsRoot, vorlage.Ordner, textur.Dateiname), datei);
            }
        }
    }
}
