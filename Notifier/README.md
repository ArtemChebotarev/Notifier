# Notifier — Back-End Home Assignment (back01)

## Tech Stack

- Built with .NET 9 / C#
---

## Solution Structure

```
Notifier.sln
├── Notifier/            # Class library — the core notification client
├── Notifier.Cli/        # Console app — reads stdin, drives the library
├── Notifier.Reader/     # ASP.NET Core app — test HTTP endpoint
└── messages.txt         # Sample messages for manual testing
```

### `Notifier` — the library

Contains the reusable notification client. Three key types:

#### Architectural approach

**Non-blocking callers, bounded back-pressure, concurrent delivery.**

```
caller
  │  NotifyAsync() — returns as soon as message is written to channel
  ▼
┌─────────────────────────────────────┐
│  BoundedChannel<string>  (cap=100)  │  ← back-pressure: caller blocks only
│                                     │    when the queue is full
└──────┬──────────────────────────────┘
       │  ReadAllAsync()
  ┌────┴─────────────────────────────────┐
  │  Worker 1  │  Worker 2  │  Worker N  │  ← concurrency=4 by default
  │  HTTP POST │  HTTP POST │  HTTP POST │
  └────────────────────────────────────-─┘
       │
  OnDeliveryFailed event (caller-subscribed)
```

- **Spike handling** — the bounded channel absorbs bursts up to `Capacity` messages before applying back-pressure. Callers are never dropped silently.
- **Concurrency without exhausting file descriptors** — the worker count is capped (`Concurrency` option), so the number of simultaneous open sockets is predictable.
- **Graceful drain** — `DisposeAsync` closes the channel writer and `await Task.WhenAll(_workers)` ensures every queued message is attempted before the process exits.

---

### `Notifier.Cli` — the CLI tool

Reads lines from **stdin** and sends each one through `HttpNotifier`.

Key behaviours:
- `--url <URL>` (required) — destination endpoint.
- `--interval <TimeSpan>` (optional, default `00:00:05`) — minimum delay between sends.
- **Producer / consumer split** — a `Channel.CreateUnbounded<string>` decouples stdin reading from sending, so slow senders never stall the reader.
- **Graceful shutdown on SIGINT (Ctrl+C)** — cancels the reader; the sender drains whatever is already queued before exiting.
- Delivery failures are printed to stderr via the `OnDeliveryFailed` event.

---

### `Notifier.Reader` — test endpoint _(not part of the requirements)_

A minimal ASP.NET Core app that listens on `http://localhost:8080` and exposes:

```
POST /notify
```

Every third request returns an HTTP 500 to exercise the error-handling path in the library. All other requests log and echo the received body. This makes it easy to verify both the happy path and the `OnDeliveryFailed` callback without needing an external service.

---

### `messages.txt`

A plain-text file with one message per line, used as sample input for manual test runs:

```bash
notifier --url http://localhost:8080/notify < messages.txt
```

---

## How to Run

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

### 1 — Start the test endpoint (Notifier.Reader)

Open a terminal and run:

```bash
cd Notifier.Reader
dotnet run
```

The server starts on `http://localhost:8080`. Leave this terminal open.

### 2 — Run the CLI tool (Notifier.Cli)

Open a **second** terminal and run:

```bash
cd Notifier.Cli
dotnet run -- --url http://localhost:8080/notify < ../messages.txt
```

Or specify a custom interval (e.g. 2 seconds):

```bash
dotnet run -- --url http://localhost:8080/notify --interval 00:00:02 < ../messages.txt
```

The CLI will read each line from `messages.txt`, queue it, and send it to the Reader. You will see delivery logs in the CLI terminal and reception logs (including simulated failures) in the Reader terminal.

### Graceful shutdown

While the CLI is running (e.g. with a long-lived pipe), press **Ctrl+C**. The CLI will:
1. Stop accepting new stdin input.
2. Finish sending all messages already in the queue.
3. Exit cleanly.

