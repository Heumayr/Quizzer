using Quizzer.DataModels.Transfer.Einreichung;
using System.Net;

namespace Quizzer.Client
{
    /// <summary>Fragen von Freunden (M51, Nr. 14): Einladungslinks und wartende Einreichungen des eigenen Kontos.</summary>
    public sealed partial class QuizzerApiClient
    {
        public Task<EinreichungenUebersicht> GetEinreichungenAsync(CancellationToken ct = default)
            => SendAsync<EinreichungenUebersicht>(HttpMethod.Get, "einreichungen", null, authorized: true, ct);

        public Task<EinreichLinkDto> CreateEinreichLinkAsync(NeuerEinreichLink neu, CancellationToken ct = default)
            => SendAsync<EinreichLinkDto>(HttpMethod.Post, "einreichungen/links", neu, authorized: true, ct);

        public Task DeleteEinreichLinkAsync(Guid id, CancellationToken ct = default)
            => SendAsync<object>(HttpMethod.Delete, $"einreichungen/links/{id}", null, authorized: true, ct);

        /// <summary><c>null</c>, wenn die Einreichung kein Bild hat oder nicht mehr da ist.</summary>
        public async Task<byte[]?> GetEinreichungBildAsync(Guid id, CancellationToken ct = default)
        {
            using var response = await SendRawAsync(() => new HttpRequestMessage(HttpMethod.Get, $"einreichungen/{id}/bild"), ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            await EnsureSuccessAsync(response, ct);
            return await response.Content.ReadAsByteArrayAsync(ct);
        }

        /// <summary>Entfernt die Einreichung am Server. Schon weg zählt als erledigt.</summary>
        public async Task DeleteEinreichungAsync(Guid id, CancellationToken ct = default)
        {
            using var response = await SendRawAsync(() => new HttpRequestMessage(HttpMethod.Delete, $"einreichungen/{id}"), ct);

            if (response.StatusCode != HttpStatusCode.NotFound)
                await EnsureSuccessAsync(response, ct);
        }
    }
}
