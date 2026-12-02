namespace ProfkomBackend.Services.Signature
{
    /// <summary>
    /// Провайдер кваліфікованого електронного підпису (Дія.Підпис тощо).
    /// Решта коду працює через <see cref="ISignatureService"/> і не залежить від конкретного провайдера.
    /// </summary>
    public interface ISignatureProvider
    {
        /// <summary>Стабільна назва провайдера, зберігається в реєстрі підписів (напр. "diia").</summary>
        string Name { get; }

        /// <summary>Ініціалізує сесію підписання. <paramref name="request"/> уже провалідований.</summary>
        Task<SignatureSessionStarted> StartAsync(SignatureStartRequest request, CancellationToken ct);

        /// <returns>null, якщо провайдер не знає такої сесії (або вона вже видалена за терміном зберігання).</returns>
        Task<SignatureProviderStatus?> GetStatusAsync(string sessionId, CancellationToken ct);

        /// <returns>Підписаний контейнер або null, якщо сесію ще не підписано.</returns>
        Task<SignedContainer?> GetSignedContainerAsync(string sessionId, CancellationToken ct);
    }
}
