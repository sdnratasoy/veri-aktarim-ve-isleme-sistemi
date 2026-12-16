using System.Threading.Channels;
using CustomerImport.Application.Abstractions;

namespace CustomerImport.Infrastructure.Processing;

/// <summary>Bellek içi kuyruk. Kalıcılık <see cref="Persistence.PostgresImportJobRepository"/> tarafındadır; açılışta kurtarma oradan yapılır.</summary>
public sealed class ImportJobQueue : IImportJobQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>();

    public ValueTask EnqueueAsync(Guid jobId, CancellationToken cancellationToken) =>
        _channel.Writer.WriteAsync(jobId, cancellationToken);

    public IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
