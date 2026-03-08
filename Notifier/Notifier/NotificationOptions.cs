namespace Notifier;
/// <summary>
/// Configuration for a notifier instance.
/// Passed once at call-site so future options (headers, timeout, retries, etc.)
/// can be added here without changing the <see cref="INotifier"/> signature.
/// </summary>
public sealed class NotificationOptions
{
    /// <param name="url">The endpoint to send notifications to.</param>
    /// <param name="capacity">
    ///   Maximum number of messages that can be buffered before the caller blocks.
    ///   Defaults to 100.
    /// </param>
    /// <param name="concurrency">
    ///   Number of parallel background workers that send HTTP requests.
    ///   Defaults to 4.
    /// </param>
    public NotificationOptions(Uri url, int capacity = 100, int concurrency = 4)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (concurrency <= 0) throw new ArgumentOutOfRangeException(nameof(concurrency));

        Url = url;
        Capacity = capacity;
        Concurrency = concurrency;
    }

    /// <summary>The endpoint to send notifications to.</summary>
    public Uri Url { get; }

    /// <summary>Maximum number of pending messages in the internal queue.</summary>
    public int Capacity { get; }

    /// <summary>Number of concurrent background sender tasks.</summary>
    public int Concurrency { get; }
}
