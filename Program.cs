using Google.GenAI;
using Microsoft.Extensions.AI;
using SmartSupportAgent;

var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("ERROR: GEMINI_API_KEY environment variable is not set.");
    return;
}

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Serves wwwroot/index.html automatically at root URL
app.UseDefaultFiles();
app.UseStaticFiles();

string[] modelNames = ["gemini-3.5-flash-lite", "gemini-3.8-flash"];
var genAiClient = new Client(apiKey: apiKey);

var clients = modelNames
    .Select(name => (
        ModelName: name,
        Client: genAiClient
            .AsIChatClient(name)
            .AsBuilder()
            .UseFunctionInvocation()
            .Build()))
    .ToArray();

var tools = new SupportTools();
ChatOptions options = new()
{
    Tools =
    [
        AIFunctionFactory.Create(tools.GetOrderById),
        AIFunctionFactory.Create(tools.CheckReturnEligibility),
        AIFunctionFactory.Create(tools.PrepareDraftReply),
        AIFunctionFactory.Create(tools.PrepareOrderCancel),
        AIFunctionFactory.Create(tools.EscalateToHuman)
    ]
};

const string systemPrompt = """
    You are an e-commerce customer support assistant.
    Analyze each incoming customer message:
    1. If an order ID is mentioned, always look up the order in the database first.
    2. If the customer requests a return, always check return eligibility.
    3. If the customer wants to cancel an undelivered order, call PrepareOrderCancel.
    4. For address changes, damaged/broken items, billing issues, or anything outside your authority, call EscalateToHuman.
    5. Prepare a polite, clear English reply draft based only on verified data and call PrepareDraftReply.
    6. Never fabricate any information that does not exist in the system.
    """;

List<ChatMessage> messages = [new(ChatRole.System, systemPrompt)];

// 1. Chat endpoint
app.MapPost("/api/chat", async (ChatRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Message))
        return Results.BadRequest(new { error = "Message cannot be empty." });

    tools.ToolLogs.Clear();
    tools.ClearTurnEscalation();
    messages.Add(new(ChatRole.User, request.Message));

    var response = await SendWithRetryAndFallbackAsync(clients, messages, options);
    if (response is null)
    {
        messages.RemoveAt(messages.Count - 1);
        return Results.StatusCode(503);
    }

    messages.AddMessages(response);

    return Results.Ok(new
    {
        reply = response.Text,
        draft = tools.LatestDraft,
        cancel = tools.LatestCancel,
        escalation = tools.LatestEscalation,
        toolsUsed = tools.ToolLogs.ToArray()
    });
});

// 2. Draft approval and rejection endpoints
app.MapPost("/api/drafts/approve", () =>
{
    var file = tools.ApproveAndSaveDraft();
    return file is null
        ? Results.BadRequest(new { message = "No pending reply draft." })
        : Results.Ok(new { message = $"Draft approved and saved to '{file}'." });
});

app.MapPost("/api/drafts/reject", () =>
{
    tools.DiscardDraft();
    return Results.Ok(new { message = "Draft rejected." });
});

// 3. Cancellation approval and dismissal endpoints
app.MapPost("/api/cancellations/approve", () =>
{
    var result = tools.ApproveCancel();
    return result is null
        ? Results.BadRequest(new { message = "No pending cancellation request." })
        : Results.Ok(new { message = result });
});

app.MapPost("/api/cancellations/reject", () =>
{
    tools.DiscardCancel();
    return Results.Ok(new { message = "Cancellation request dismissed." });
});

// 4. Reset conversation endpoint
app.MapPost("/api/reset", () =>
{
    messages = [new(ChatRole.System, systemPrompt)];
    tools.ClearAll();
    return Results.Ok();
});

app.Run();

static async Task<ChatResponse?> SendWithRetryAndFallbackAsync(
    (string ModelName, IChatClient Client)[] clients,
    List<ChatMessage> messages,
    ChatOptions options)
{
    foreach (var (modelName, client) in clients)
    {
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                return await client.GetResponseAsync(messages, options);
            }
            catch (Exception ex) when (ex is ServerError or HttpRequestException)
            {
                if (attempt < 2)
                    await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }

    return null;
}

record ChatRequest(string Message);
