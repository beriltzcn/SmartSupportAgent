using Google.GenAI;
using Microsoft.Extensions.AI;
using SmartSupportAgent;

var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("HATA: GEMINI_API_KEY ortam değişkeni tanımlı değil.");
    return;
}

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// wwwroot klasöründeki index.html dosyasını otomatik açar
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
    Sen bir e-ticaret müşteri destek asistanısın.
    Gelen müşteri mesajını analiz et:
    1. Sipariş numarası varsa önce veritabanından siparişi sorgula.
    2. Müşteri iade istiyorsa mutlaka iade uygunluğunu kontrol et.
    3. Müşteri henüz teslim edilmemiş bir siparişi iptal etmek isterse PrepareOrderCancel aracını çağır.
    4. Adres değişikliği, kırık/hasarlı ürün, fatura veya yetkin dışındaki bir konuda EscalateToHuman aracını çağır.
    5. Müşteri hangi dilde yazdıysa o dilde (Türkçe veya İngilizce) kibar bir cevap taslağı hazırla ve PrepareDraftReply aracını çağır.
    6. Sistemde olmayan hiçbir bilgiyi uydurma.
    """;

List<ChatMessage> messages = [new(ChatRole.System, systemPrompt)];

// 1. Sohbet endpoint'i
app.MapPost("/api/chat", async (ChatRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Message))
        return Results.BadRequest(new { error = "Mesaj boş olamaz." });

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

// 2. Taslak onaylama ve reddetme endpoint'leri
app.MapPost("/api/drafts/approve", () =>
{
    var file = tools.ApproveAndSaveDraft();
    return file is null
        ? Results.BadRequest(new { message = "Onay bekleyen taslak yok." })
        : Results.Ok(new { message = $"Taslak onaylandı ve '{file}' dosyasına kaydedildi." });
});

app.MapPost("/api/drafts/reject", () =>
{
    tools.DiscardDraft();
    return Results.Ok(new { message = "Taslak iptal edildi." });
});

app.MapPost("/api/cancellations/approve", () =>
{
    var result = tools.ApproveCancel();
    return result is null
        ? Results.BadRequest(new { message = "Onay bekleyen iptal talebi yok." })
        : Results.Ok(new { message = result });
});

app.MapPost("/api/cancellations/reject", () =>
{
    tools.DiscardCancel();
    return Results.Ok(new { message = "İptal talebi reddedildi." });
});

// 3. Yeni konuşma başlatma endpoint'i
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