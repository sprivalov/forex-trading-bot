namespace Apex.Application.Shutdown;

public interface IRiskStateFlusher
{
    Task FlushAsync(CancellationToken cancellationToken);
}
