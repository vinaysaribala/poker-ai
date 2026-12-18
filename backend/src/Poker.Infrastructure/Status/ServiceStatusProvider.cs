using Poker.Application.Status;
using Poker.Domain;

namespace Poker.Infrastructure.Status;

public sealed class ServiceStatusProvider : IStatusProvider
{
    public Task<ApiStatus> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(
            new ApiStatus("ok", "Poker.Api", "1.0.0"));
    }
}
