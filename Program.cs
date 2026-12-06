using Google.GenAI;
using Microsoft.Extensions.AI;
using SmartSupportAgent;

var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("HATA: GEMINI_API_KEY ortam değişkeni tanımlı değil.");
    return;
}

IChatClient chatClient = new Client(apiKey: apiKey)
    .AsIChatClient("gemini-3.5-flash-lite")
    .AsBuilder()
    .UseFunctionInvocation()
    .Build();

var tools = new SupportTools();
ChatOptions options = new()
{
    Tools =
    [
        AIFunctionFactory.Create(tools.GetOrderById),
        AIFunctionFactory.Create(tools.CheckReturnEligibility),
        AIFunctionFactory.Create(tools.SaveDraftReply)
    ]
};

const string systemPrompt = """
    Sen bir e-ticaret müşteri destek asistanısın.
    Gelen müşteri mesajını analiz et:
    1. Sipariş numarası varsa önce veritabanından siparişi sorgula.
    2. Müşteri iade istiyorsa mutlaka iade uygunluğunu kontrol et.
    3. Edindiğin gerçek bilgilere dayanarak kibar bir Türkçe cevap taslağı hazırla ve SaveDraftReply aracını çağır.
    4. Sistemde olmayan hiçbir bilgiyi uydurma.
    """;

Console.WriteLine("Müşteri mesajını yazın:");
Console.Write("> ");
var customerMessage = Console.ReadLine();

if (string.IsNullOrWhiteSpace(customerMessage))
    return;

List<ChatMessage> messages =
[
    new(ChatRole.System, systemPrompt),
    new(ChatRole.User, customerMessage)
];

var response = await chatClient.GetResponseAsync(messages, options);

Console.WriteLine("\n=== ASİSTAN ÖZETİ ===");
Console.WriteLine(response.Text);