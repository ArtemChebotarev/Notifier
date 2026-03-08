using System.Threading.Channels;

namespace Notifier;

/// <summary>
/// Production implementation of <see cref="INotifier"/>.
///
/// Responsible for HTTP delivery and surfacing failures via <see cref="OnDeliveryFailed"/>.
/// Queuing and worker-pool management are delegated to <see cref="NotificationDispatcher"/>.
/// </summary>
public sealed class HttpNotifier : INotifier
{
    private readonly Uri _url;
    private readonly HttpClient _http;
    private readonly NotificationDispatcher _dispatcher;

    public HttpNotifier(NotificationOptions options) : this(options, new HttpClient()) { }

    // Internal constructor allows tests to inject a custom HttpClient.
    internal HttpNotifier(NotificationOptions options, HttpClient http)
    {
        _url = options.Url;
        _http = http;
        _dispatcher = new NotificationDispatcher(DeliverAsync, options);
    }

    public event Action<string, Exception>? OnDeliveryFailed;

    /// <inheritdoc />
    /// <remarks>
    /// Returns as soon as the message is accepted into the internal queue.
    /// Does not wait for the HTTP request to complete.
    /// Subscribe to <see cref="OnDeliveryFailed"/> to observe delivery failures.
    /// </remarks>
    public Task NotifyAsync(string message, CancellationToken cancellationToken)
        => _dispatcher.EnqueueAsync(message, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// Stops accepting new messages, drains the queue, waits for all workers
    /// to finish, then disposes the <see cref="HttpClient"/>. Safe to call multiple times.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        await _dispatcher.DisposeAsync().ConfigureAwait(false);
        _http.Dispose();
    }

    private async Task DeliverAsync(string message)
    {
        try
        {
            using var content = new StringContent(message);
            using var response = await _http.PostAsync(_url, content).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            OnDeliveryFailed?.Invoke(message, ex);
        }
    }
}
