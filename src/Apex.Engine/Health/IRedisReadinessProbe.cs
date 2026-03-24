namespace Apex.Engine.Health;

public interface IRedisReadinessProbe
{
    Task<bool> IsReadyAsync(CancellationToken cancellationToken);
}
