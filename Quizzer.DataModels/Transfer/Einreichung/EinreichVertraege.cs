using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.DataModels.Transfer.Einreichung
{
    /// <summary>
    /// Fragen von Freunden im Browser (M51, Nr. 14). Die Grenzen gelten am Server; das WPF zeigt sie nur an.
    /// </summary>
    public static class EinreichGrenzen
    {
        /// <summary>Der Pfad der Seite, an dem der Code hängt: <c>https://…/einreichen/{code}</c>.</summary>
        public const string Seitenpfad = "/einreichen";

        public const int MaxLinksJeKonto = 10;
        public const int MaxLinkName = 60;
        public const int MaxGueltigTage = 180;
        public const int MaxOffenJeLink = 50;
        public const int MaxOffenGesamt = 500;
        public const int MaxBildBytes = 12 * 1024 * 1024; // ein Handyfoto in voller Größe
        public const long MaxAblageBytes = 500L * 1024 * 1024;
        public const int MaxName = 40;
    }

    /// <summary>Ein Einladungslink. Wer ihn hat, darf bis <see cref="GueltigBis"/> Fragen einreichen, sonst nichts.</summary>
    public sealed record EinreichLinkDto(Guid Id, string Name, string Code, DateTimeOffset ErstelltAm, DateTimeOffset GueltigBis, int Offen);

    public sealed record NeuerEinreichLink(string Name, int GueltigTage);

    /// <summary>
    /// Eine eingereichte Frage, die auf die Freigabe wartet. <see cref="Id"/> vergibt der Server; sie wird beim
    /// Freigeben die Id der Frage, damit eine zweite Freigabe keine zweite Frage anlegt.
    /// </summary>
    public sealed class EinreichungDto
    {
        public Guid Id { get; set; }

        public Guid LinkId { get; set; }

        public string LinkName { get; set; } = string.Empty;

        public string Von { get; set; } = string.Empty;

        public DateTimeOffset EingereichtAm { get; set; }

        public KiFrageEntwurf Entwurf { get; set; } = new();

        /// <summary><c>image/jpeg</c>, <c>image/png</c> oder <c>image/webp</c>; <c>null</c> ohne Bild.</summary>
        public string? BildTyp { get; set; }
    }

    public sealed record EinreichungenUebersicht(List<EinreichLinkDto> Links, List<EinreichungDto> Einreichungen);
}
