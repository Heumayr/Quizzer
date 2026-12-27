using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>
    /// Das Spiel auf Papier (M82): alle Fragen mit Lösung, wie sie im Spielfeld liegen. Zum Vorbereiten und als Rückhalt, wenn
    /// am Abend der Rechner streikt. Hier entsteht der Inhalt, die Seite schreibt <see cref="SpickzettelSeite"/>.
    /// </summary>
    public sealed record Spickzettel(string Spiel, IReadOnlyList<Spickzettelspalte> Spalten)
    {
        /// <param name="spiel">Das Spiel mit Zellen und Überschriften.</param>
        /// <param name="fragen">Seine Fragen samt Schritten; was fehlt, kommt aus der Zelle.</param>
        public static Spickzettel Lies(Game spiel, IReadOnlyDictionary<Guid, QuestionBase> fragen)
        {
            ArgumentNullException.ThrowIfNull(spiel);

            var spalten = spiel.SpielbareZellen
                .GroupBy(z => z.X)
                .OrderBy(g => g.Key)
                .Select(g => new Spickzettelspalte(
                    SpielfeldFueller.Ueberschrift(spiel, g.Key) ?? $"Spalte {g.Key + 1}",
                    [.. g.OrderBy(z => z.Y).Select(z => Eintrag(spiel, z, fragen.GetValueOrDefault(z.QuestionBaseId!.Value) ?? z.QuestionBase!))]));

            return new Spickzettel(spiel.Designation?.Trim() ?? string.Empty, [.. spalten]);
        }

        /// <summary>Eine Frage für sich, ohne Zelle. Von einem Minispiel steht nur der Kopf da: seine Regeln hängen am Spiel.</summary>
        public static Spickzettelfrage Lies(QuestionBase frage)
        {
            ArgumentNullException.ThrowIfNull(frage);

            var kopf = new Spickzettelfrage(0, frage.Points, frage.MinusPoints, frage.TypDisplayName, string.Empty,
                Kurz(frage), Text(frage), [], string.Empty, frage.Notes?.Trim() ?? string.Empty);

            if (frage is MinigameQuestion)
                return kopf;

            var stand = KiFragenleser.Lies(frage);
            var geloest = Eingabewertung.Loesung(frage);

            return kopf with
            {
                Nummeriert = frage.Typ is not (QuestionType.MultipleChoice or QuestionType.TrueFalse or QuestionType.Matching),
                Zeilen = [.. stand.Frage.Zeilen.Select(z => Zeile(frage.Typ, z))],
                Zusatz = string.Join(" · ", stand.Zusatz ?? []),
                Loesung = geloest.Length > 0 && !stand.Frage.Aufloesung.Contains(geloest, StringComparison.CurrentCultureIgnoreCase)
                    ? string.Join(" – ", new[] { geloest, stand.Frage.Aufloesung }.Where(t => t.Length > 0))
                    : stand.Frage.Aufloesung,
            };
        }

        private static Spickzettelfrage Eintrag(Game spiel, GameGridCoordinate zelle, QuestionBase frage)
        {
            var regel = zelle.SpecialRule != CellSpecialRule.None && SpecialRuleProfiles.TryFor(zelle.SpecialRule, out var profil)
                ? profil.DisplayName
                : string.Empty;
            var eintrag = Lies(frage) with { Zeile = zelle.Y, Punkte = zelle.CurrentPoints, Minuspunkte = zelle.CurrentMinusPoints, Sonderregel = regel };

            return frage is not MinigameQuestion minispiel ? eintrag : eintrag with
            {
                Typ = $"Minispiel „{MinigameProfiles.For(minispiel.Kind).DisplayName}“",
                Zeilen = [new(MinigameProfiles.RulesFor(minispiel, spiel), Richtig: false)],
            };
        }

        private static string Kurz(QuestionBase frage)
            => (string.IsNullOrWhiteSpace(frage.DesignationShort) ? frage.Designation : frage.DesignationShort)?.Trim() ?? string.Empty;

        private static string Text(QuestionBase frage)
            => (string.IsNullOrWhiteSpace(frage.QuestionText) ? frage.Designation : frage.QuestionText)?.Trim() ?? string.Empty;

        private static Spickzettelzeile Zeile(QuestionType typ, KiZeile zeile) => typ switch
        {
            QuestionType.Matching => new($"{zeile.Text} → {zeile.Partner}", false),
            QuestionType.TrueFalse => new($"{zeile.Text} ({(zeile.Richtig ? "wahr" : "falsch")})", zeile.Richtig),
            _ => new(zeile.Text, zeile.Richtig),
        };
    }

    public sealed record Spickzettelspalte(string Name, IReadOnlyList<Spickzettelfrage> Fragen);

    /// <param name="Zeile">Ab 0, wie die Zelle.</param>
    /// <param name="Sonderregel">Der Name der Regel auf der Zelle, sonst leer.</param>
    public sealed record Spickzettelfrage(int Zeile, int Punkte, int Minuspunkte, string Typ, string Sonderregel, string Kurz, string Text,
        IReadOnlyList<Spickzettelzeile> Zeilen, string Loesung, string Notizen)
    {
        /// <summary>Hinweise, Reihenfolge und Ranglisten zählen mit, Antworten zur Wahl nicht.</summary>
        public bool Nummeriert { get; init; }

        /// <summary>Was sonst noch am Beamer erscheint, vor allem Bilder und Töne.</summary>
        public string Zusatz { get; init; } = string.Empty;
    }

    /// <summary>Ein Hinweis, eine Antwort, ein Paar - und ob es die richtige Antwort ist.</summary>
    public sealed record Spickzettelzeile(string Text, bool Richtig);
}
