using System.Threading.Channels;

namespace Notifier;

/// <summary>
/// Owns the bounded channel and the fixed worker pool.
/// Accepts messages via <see cref="EnqueueAsync"/> and forwards each one
/// to the provided <paramref name="deliver"/> delegate on a background worker.
/// </summary>
internal sealed class NotificationDispatcher : IAsyncDisposable
{
    private readonly Func<string, Task> _deliver;
    private readonly Channel<string> _channel;
    private readonly Task[] _workers;

    private int _disposed;

    internal NotificationDispatcher(Func<string, Task> deliver, NotificationOptions options)
    {
        _deliver = deliver;

        _channel = Channel.CreateBounded<string>(new BoundedChannelOptions(options.Capacity)
        {
            SingleWriter = false,
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait
        });

        _workers = new Task[options.Concurrency];
        for (int i = 0; i < options.Concurrency; i++)
            _workers[i] = Task.Run(RunWorkerAsync);
    }

    /// <summary>
    /// Enqueues a message for delivery. Returns as soon as the message is
    /// accepted into the channel — never waits for the HTTP request.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the dispatcher has already been disposed.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// Thrown if <paramref name="cancellationToken"/> is cancelled while waiting
    /// for space in a full channel.
    /// </exception>
    internal async Task EnqueueAsync(string message, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) == 1, this);

        try
        {
            await _channel.Writer.WriteAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            throw new InvalidOperationException("Cannot submit notifications after the notifier has been disposed.");
        }
    }

    /// <summary>
    /// Completes the channel writer so no new messages are accepted,
    /// then waits for all workers to drain the remaining queue.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        _channel.Writer.Complete();
        await Task.WhenAll(_workers).ConfigureAwait(false);
    }

    private async Task RunWorkerAsync()
    {
        await foreach (string message in _channel.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            await _deliver(message).ConfigureAwait(false);
        }
    }
}
