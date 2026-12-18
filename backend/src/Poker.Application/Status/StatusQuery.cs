using Poker.Domain;

namespace Poker.Application.Status;

public sealed class StatusQuery(IStatusProvider provider)
{
    public Task<ApiStatus> GetAsync(CancellationToken cancellationToken)
    {
        return provider.GetAsync(cancellationToken);
    }
}
