using ProfkomBackend.Services.DiiaSign;

namespace ProfkomBackend.Services.Signature
{
    /// <summary>
    /// Провайдер «Дія.Підпис» поверх окремого diia-sign-service.
    /// Дія підписує хеш PDF і повертає відокремлений CAdES-підпис (.p7s).
    /// </summary>
    public class DiiaSignatureProvider : ISignatureProvider
    {
        public const string ProviderName = "diia";

        private readonly IDiiaSignClient _client;

        public DiiaSignatureProvider(IDiiaSignClient client) => _client = client;

        public string Name => ProviderName;

        public async Task<SignatureSessionStarted> StartAsync(SignatureStartRequest request, CancellationToken ct)
        {
            try
            {
                var started = request.Pdf is not null
                    ? await _client.StartAsync(request.Pdf, request.DocumentInstanceId, request.ExpectedSignerRnokpp, request.FileName, ct)
                    : await _client.StartWithHashAsync(request.Sha256!, request.DocumentInstanceId, request.ExpectedSignerRnokpp, request.FileName, ct);

                return new SignatureSessionStarted(
                    started.RequestId,
                    ProviderName,
                    started.Deeplink,
                    started.DeeplinkExpiresAtUtc,
                    started.Sha256,
                    string.IsNullOrEmpty(started.Kupyna256) ? null : started.Kupyna256);
            }
            catch (DiiaSignValidationException ex)
            {
                throw new SignatureValidationException(ex.Message);
            }
            catch (DiiaSignUnavailableException ex)
            {
                throw new SignatureUnavailableException(ex.Message, ex);
            }
        }

        public async Task<SignatureProviderStatus?> GetStatusAsync(string sessionId, CancellationToken ct)
        {
            DiiaSignStatusResult? status;
            try
            {
                status = await _client.GetStatusAsync(sessionId, ct);
            }
            catch (DiiaSignUnavailableException ex)
            {
                throw new SignatureUnavailableException(ex.Message, ex);
            }
            if (status is null) return null;

            var signer = status.Signer is { } s
                ? new SignerInfo(s.FullName, s.Rnokpp, s.CertificateSerial, s.CertificateIssuer, s.SigningTimeUtc)
                : null;
            return new SignatureProviderStatus(status.RequestId, Map(status.Status), status.FailureReason, signer);
        }

        public async Task<SignedContainer?> GetSignedContainerAsync(string sessionId, CancellationToken ct)
        {
            try
            {
                var p7s = await _client.DownloadSignatureAsync(sessionId, ct);
                return p7s is null ? null : new SignedContainer(p7s, SignatureContainerFormat.CadesDetached);
            }
            catch (DiiaSignUnavailableException ex)
            {
                throw new SignatureUnavailableException(ex.Message, ex);
            }
        }

        private static SignatureStatus Map(DiiaSignStatus status) => status switch
        {
            DiiaSignStatus.Pending => SignatureStatus.Pending,
            DiiaSignStatus.Processing => SignatureStatus.Processing,
            DiiaSignStatus.Signed => SignatureStatus.Signed,
            DiiaSignStatus.Rejected => SignatureStatus.Rejected,
            DiiaSignStatus.Refused => SignatureStatus.Refused,
            DiiaSignStatus.Expired => SignatureStatus.Expired,
            _ => throw new SignatureUnavailableException($"Невідомий статус Дія.Підпис: {status}")
        };
    }
}
