using Poker.Domain;

namespace Poker.Application.Status;

public interface IStatusProvider
{
    Task<ApiStatus> GetAsync(CancellationToken cancellationToken);
}
