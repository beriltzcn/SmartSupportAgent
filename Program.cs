using Google.GenAI;
using Microsoft.Extensions.AI;
using SmartSupportAgent;

var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("HATA: GEMINI_API_KEY ortam değişkeni tanımlı değil.");
    return;
}

// 1. Birincil ve yedek modelleri tanımlıyoruz
string[] modelNames = ["gemini-3.8-flash", "gemini-3.5-flash-lite"];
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
        AIFunctionFactory.Create(tools.SaveDraftReply)
    ]
};

const string systemPrompt = """
    Sen bir e-ticaret müşteri destek asistanısın.
    Gelen müşteri mesajını analiz et:
    1. Sipariş numarası varsa önce veritabanından siparişi sorgula.
    2. Müşteri iade istiyorsa mutlaka iade uygunluğunu kontrol et.
    3. Müşteri hangi dilde yazdıysa o dilde (Türkçe veya İngilizce) kibar bir cevap taslağı hazırla ve SaveDraftReply aracını çağır.
    4. Sistemde olmayan hiçbir bilgiyi uydurma.
    """;

List<ChatMessage> messages = [new(ChatRole.System, systemPrompt)];

Console.WriteLine("=== SmartSupportAgent Başladı ===");
Console.WriteLine("Komutlar: 'yeni' (yeni konuşma), 'cikis' veya boş Enter (kapat)\n");

// 2. Sürekli sohbet döngüsü
while (true)
{
    Console.Write("Müşteri > ");
    var input = Console.ReadLine();

    if (string.IsNullOrWhiteSpace(input) || input.Equals("cikis", StringComparison.OrdinalIgnoreCase))
        break;

    if (input.Equals("yeni", StringComparison.OrdinalIgnoreCase))
    {
        messages = [new(ChatRole.System, systemPrompt)];
        Console.WriteLine("[Yeni konuşma başlatıldı]\n");
        continue;
    }

    messages.Add(new(ChatRole.User, input));

    var response = await SendWithRetryAndFallbackAsync(clients, messages, options);
    if (response is null)
    {
        // Başarısız mesajı geçmişten çıkar ki konuşma bozulmasın
        messages.RemoveAt(messages.Count - 1);
        Console.WriteLine("Üzgünüm, şu an tüm modeller meşgul. Biraz sonra tekrar deneyin.\n");
        continue;
    }

    // Asistanın cevabını konuşma geçmişine ekle (hafıza)
    messages.AddMessages(response);

    Console.WriteLine("\n=== ASİSTAN ÖZETİ ===");
    Console.WriteLine(response.Text);
    Console.WriteLine();
}

// 3. Tekrar deneme ve yedek modele geçiş metodu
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
                Console.WriteLine($"[UYARI] {modelName} yanıt veremedi (Deneme {attempt}/2): {ex.Message}");

                if (attempt < 2)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2));
                }
                else
                {
                    Console.WriteLine($"[YEDEK MODEL] {modelName} yerine sıradaki modele geçiliyor...");
                }
            }
        }
    }

    return null;
}