using System.Threading.Channels;

namespace Notifier.Cli;

class Program
{
    static async Task Main(string[] args)
    {
        if (!TryParseArgs(args, out Uri? url, out TimeSpan interval))
            return;
        
        Console.WriteLine($"Starting. URL={url}, Interval={interval}");
        
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            Console.WriteLine("\nShutdown requested. Finishing queued messages...");
            cts.Cancel();
        };
        
        var options = new NotificationOptions(url!);
        await using INotifier notifier = new HttpNotifier(options);
        notifier.OnDeliveryFailed += (msg, ex) =>
            Console.Error.WriteLine($"[error] {msg}: {ex.Message}");
        
        var channel = Channel.CreateUnbounded<string>();
        
        var producer = Task.Run(() => RunReaderAsync(channel.Writer, cts.Token));
        var consumer = Task.Run(() => RunSenderAsync(channel.Reader, interval, notifier, cts.Token));

        await producer;
        await consumer;
    }

    static bool TryParseArgs(string[] args, out Uri? url, out TimeSpan interval)
    {
        const int defaultIntervalSeconds = 5;
        url = null;
        interval = TimeSpan.FromSeconds(defaultIntervalSeconds);

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--url" && i + 1 < args.Length)
            {
                if (!Uri.TryCreate(args[++i], UriKind.Absolute, out url))
                {
                    Console.Error.WriteLine("Error: --url must be a valid absolute URL.");
                    return false;
                }
            }
            else if (args[i] == "--interval" && i + 1 < args.Length)
            {
                if (!TimeSpan.TryParse(args[++i], out interval))
                {
                    Console.Error.WriteLine("Error: --interval must be a valid TimeSpan (e.g. 00:00:05).");
                    return false;
                }
            }
        }

        if (url is null)
        {
            Console.Error.WriteLine("Error: --url is required.");
            Console.Error.WriteLine("Usage: notifier --url <url> [--interval <timespan>]");
            return false;
        }

        return true;
    }

    static async Task RunReaderAsync(ChannelWriter<string> writer, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line = await Console.In.ReadLineAsync(cancellationToken);

                if (line is null) // EOF
                    break;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                await writer.WriteAsync(line);
                Console.WriteLine($"[queued]  {line}");
            }
        }
        finally
        {
            writer.Complete();
            Console.WriteLine("[input]   Stdin closed. Queue writer completed.");
        }
    }

    static async Task RunSenderAsync(ChannelReader<string> reader, TimeSpan interval, INotifier notifier, CancellationToken cancellationToken)
    {
        await foreach (string message in reader.ReadAllAsync(CancellationToken.None))
        {
            Console.WriteLine($"[sending] {message}");
            await notifier.NotifyAsync(message, CancellationToken.None);
            if (interval > TimeSpan.Zero)
                await Task.Delay(interval, CancellationToken.None);
        }

        Console.WriteLine("[done]    Queue fully drained. Exiting.");
    }
}
