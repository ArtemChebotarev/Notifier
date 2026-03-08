var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:8080");

var app = builder.Build();

int requestCount = 0;

app.MapPost("/notify", async (HttpRequest request) =>
{
    int count = Interlocked.Increment(ref requestCount);

    string body = await new StreamReader(request.Body).ReadToEndAsync();

    if (count % 3 == 0)
    {
        app.Logger.LogError("[#{Count}] Simulated failure for message: {Message}", count, body);
        return Results.Problem(
            detail: $"Simulated server error on request #{count}.",
            statusCode: StatusCodes.Status500InternalServerError);
    }

    app.Logger.LogInformation("[#{Count}] Received message: {Message}", count, body);
    return Results.Ok(new { received = body, requestNumber = count });
});

app.Run();
