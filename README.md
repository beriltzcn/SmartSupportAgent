# SmartSupportAgent

.NET 10, `Microsoft.Extensions.AI` ve Google Gemini API (`Google.GenAI`) kullanılarak geliştirilmiş, araç çağırma (tool/function calling) ve insan onaylı aksiyon (human-in-the-loop) destekli müşteri destek asistanı.

## Özellikler

- **Sipariş Sorgulama (`GetOrderById`):** Müşteri mesajındaki sipariş numarasını algılayıp sipariş ve kargo bilgilerini getirir.
- **İade Uygunluk Kontrolü (`CheckReturnEligibility`):** Teslim durumu ve 14 günlük iade süresini C# iş kurallarıyla doğrular.
- **Onaylı Cevap Taslağı (`SaveDraftReply`):** Oluşturulan Türkçe yanıt taslağını kullanıcı onayına sunar (`e/h`) ve onaylanırsa `drafts/` klasörüne kaydeder.

## Kullanılan Teknolojiler

- .NET 10 Console App
- [`Google.GenAI`](https://www.nuget.org/packages/Google.GenAI) (`gemini-3.5-flash-lite`)
- [`Microsoft.Extensions.AI`](https://www.nuget.org/packages/Microsoft.Extensions.AI)

## Kurulum ve Çalıştırma

1. [Google AI Studio](https://aistudio.google.com) üzerinden ücretsiz bir `GEMINI_API_KEY` alın.
2. API anahtarını ortam değişkeni olarak tanımlayın:
   ```powershell
   setx GEMINI_API_KEY "your-api-key"
   ```
   *(Yeni bir terminal penceresi açtıktan sonra devam edin.)*
3. Projeyi çalıştırın:
   ```powershell
   dotnet run
   ```
4. Örnek test mesajları:
   - `Merhaba, ORD-101 numaralı siparişim nerede kaldı?`
   - `Merhaba, ORD-102 numaralı siparişimi iade etmek istiyorum.`
   - `ORD-103 numaralı akıllı saatimi iade edebilir miyim?`
