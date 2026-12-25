using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Einreichung;
using System.Globalization;

namespace Quizzer.Server.Einreichungen
{
    /// <summary>Eine wartende Einreichung, wie das Fenster sie zeigt.</summary>
    public sealed class EinreichungZeile(EinreichungDto einreichung)
    {
        public EinreichungDto Einreichung { get; } = einreichung;

        public string Kopf => $"{QuestionTypeProfiles.For(Einreichung.Entwurf.Typ).DisplayName} von {Einreichung.Von}";

        public string Frage => Einreichung.Entwurf.Fragetext;

        public string Herkunft => EinreichungUebersetzer.Herkunft(Einreichung);

        /// <summary>Zeilen, Sollwert und Auflösung - alles, was der Spielleiter prüfen muss.</summary>
        public string Inhalt
        {
            get
            {
                var e = Einreichung.Entwurf;
                var teile = e.Zeilen.Select((z, i) => e.Typ switch
                {
                    QuestionType.MultipleChoice => (z.Richtig ? "✓ " : "✗ ") + z.Text,
                    QuestionType.TrueFalse => (z.Richtig ? "wahr: " : "falsch: ") + z.Text,
                    QuestionType.Ordering or QuestionType.TopList => $"{i + 1}. {z.Text}",
                    QuestionType.FreeText => $"gilt: {z.Text}",
                    _ => $"Hinweis {i + 1}: {z.Text}",
                }).ToList();

                if (e.Sollwert is { } wert && Enum.TryParse<AppreciateUnit>(e.Einheit, out var einheit))
                    teile.Add($"Richtiger Wert: {wert.ToString(CultureInfo.CurrentCulture)} {AppreciateUnits.Info(einheit).Symbol}".TrimEnd());

                if (DateTime.TryParseExact(e.SollDatum, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var datum))
                    teile.Add($"Richtiges Datum: {datum:dd.MM.yyyy}");

                if (e.Aufloesung.Length > 0)
                    teile.Add("Auflösung: " + e.Aufloesung);

                return string.Join(Environment.NewLine, teile);
            }
        }
    }

    /// <summary>Ein aktiver Einladungslink in der Liste.</summary>
    public sealed class EinreichLinkZeile(EinreichLinkDto link)
    {
        public EinreichLinkDto Link { get; } = link;

        public string Name => Link.Name;

        public string Stand => $"gültig bis {Link.GueltigBis.LocalDateTime:dd.MM.yyyy}, {Link.Offen} offen";
    }
}
