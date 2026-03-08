namespace Notifier;

/// <summary>
/// Sends notification messages to a pre-configured destination.
/// <see cref="NotificationOptions"/> are supplied once at construction time.
/// Implements <see cref="IAsyncDisposable"/> so implementations can release async resources
/// (e.g. <see cref="System.Net.Http.HttpClient"/>) cleanly.
/// </summary>
public interface INotifier : IAsyncDisposable
{
    /// <param name="message">The message payload to deliver.</param>
    /// <param name="cancellationToken">Allows cooperative cancellation of the send operation.</param>
    Task NotifyAsync(string message, CancellationToken cancellationToken);
    
    // Raised on the calling context when a delivery attempt fails.
    // The caller can subscribe or ignore it.
    event Action<string, Exception> OnDeliveryFailed;
}
