using Quizzer.DataModels.Transfer.Einreichung;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Macht aus einer eingereichten Frage (M51, Nr. 14) eine Frage für den Katalog. Der Aufbau je Typ ist der des
    /// <see cref="KiEntwurfUebersetzer"/>; hier kommen Herkunft und Id dazu.
    /// </summary>
    public static class EinreichungUebersetzer
    {
        /// <param name="bildDatei">Der Name des schon abgelegten Bildes, <c>null</c> ohne Bild.</param>
        public static KiEntwurfUebersetzer.Ergebnis Baue(EinreichungDto einreichung, Guid kategorieId, string? bildDatei)
        {
            ArgumentNullException.ThrowIfNull(einreichung);

            var ergebnis = KiEntwurfUebersetzer.Baue(einreichung.Entwurf, kategorieId, _ => bildDatei, einreichung.EingereichtAm.LocalDateTime);

            if (ergebnis.Frage is not { } frage)
                return ergebnis;

            // Die Id der Einreichung: eine zweite Freigabe trifft dieselbe Frage, statt eine zweite anzulegen.
            frage.Id = einreichung.Id;
            foreach (var schritt in frage.Steps)
                schritt.QuestionBaseId = frage.Id;

            frage.Notes = Herkunft(einreichung);
            frage.KiUngeprueft = false; // freigegeben hat ein Mensch, eine KI war nie beteiligt

            return ergebnis;
        }

        /// <summary>Von wem, wann, über welchen Link - dazu Thema und Quelle, wie angegeben.</summary>
        public static string Herkunft(EinreichungDto einreichung)
        {
            var teile = new List<string>
            {
                $"Eingereicht von {einreichung.Von} am {einreichung.EingereichtAm.LocalDateTime:dd.MM.yyyy} über „{einreichung.LinkName}“.",
            };

            if (!string.IsNullOrWhiteSpace(einreichung.Entwurf.Notizen))
                teile.Add(einreichung.Entwurf.Notizen);

            if (einreichung.Entwurf.Quellen.Count > 0)
                teile.Add("Quelle laut Einreichung: " + string.Join(", ", einreichung.Entwurf.Quellen));

            return string.Join(Environment.NewLine, teile);
        }
    }
}
