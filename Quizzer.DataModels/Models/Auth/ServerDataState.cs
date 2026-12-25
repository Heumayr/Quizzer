using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Quizzer.DataModels.Models.Auth
{
    /// <summary>
    /// Der Datenstand des Servers (M68): hoechstens eine Zeile, geschrieben beim Zuruecksetzen. Steht in der Datenbank und
    /// nicht in einer Datei, damit sie in derselben Transaktion wechselt und mit einer Sicherung zurueckkommt.
    /// Wie <see cref="Account"/> nie im Abgleich; in der lokalen Datenbank eines Clients bleibt sie leer.
    /// </summary>
    [Table(nameof(ServerDataState), Schema = "auth")]
    public class ServerDataState
    {
        public const int OnlyId = 1;

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; } = OnlyId;

        /// <summary>Wechselt mit jedem Zuruecksetzen. Ein Push, der auf einem anderen Stand beruht, wird abgewiesen.</summary>
        [MaxLength(32)]
        public string DataEpoch { get; set; } = string.Empty;

        public DateTimeOffset ResetAt { get; set; }

        /// <summary>Wer zurueckgesetzt hat - ohne Fremdschluessel, das Konto darf spaeter verschwinden.</summary>
        public Guid ResetByAccountId { get; set; }
    }
}
