using System.ComponentModel;

namespace SmartSupportAgent;

public sealed record OrderInfo(
    string OrderId,
    string CustomerName,
    string Product,
    string Status,
    DateTime OrderDate,
    bool IsDelivered);

public sealed record PendingDraft(
    string Recipient,
    string Category,
    string ReplyText);

public class SupportTools
{
    private static readonly Dictionary<string, OrderInfo> Orders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ORD-101"] = new("ORD-101", "Ayşe Yılmaz", "Kablosuz Kulaklık", "Kargoda (Tahmini teslim: Yarın)", DateTime.Today.AddDays(-2), false),
        ["ORD-102"] = new("ORD-102", "Mehmet Demir", "Mekanik Klavye", "Teslim Edildi", DateTime.Today.AddDays(-5), true),
        ["ORD-103"] = new("ORD-103", "Zeynep Kaya", "Akıllı Saat", "Teslim Edildi", DateTime.Today.AddDays(-25), true)
    };

    // Web arayüzünde göstermek için çalışan araçların kaydı ve bekleyen taslak
    public List<string> ToolLogs { get; } = [];
    public PendingDraft? LatestDraft { get; private set; }

    [Description("Sipariş numarasına göre sipariş ve kargo durumunu veritabanından getirir.")]
    public string GetOrderById(
        [Description("Sipariş numarası, örneğin ORD-101")] string orderId)
    {
        ToolLogs.Add($"GetOrderById({orderId})");

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"'{orderId}' numaralı sipariş sistemde bulunamadı.";

        return $"Sipariş: {order.OrderId}, Müşteri: {order.CustomerName}, Ürün: {order.Product}, Durum: {order.Status}, Tarih: {order.OrderDate:yyyy-MM-dd}";
    }

    [Description("Bir siparişin 14 günlük iade süresine uygun olup olmadığını kontrol eder.")]
    public string CheckReturnEligibility(
        [Description("Sipariş numarası, örneğin ORD-102")] string orderId)
    {
        ToolLogs.Add($"CheckReturnEligibility({orderId})");

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"'{orderId}' numaralı sipariş bulunamadı.";

        if (!order.IsDelivered)
            return $"{order.OrderId} henüz teslim edilmediği için iade yerine kargo iptali/bekleme yapılmalıdır.";

        var daysPassed = (DateTime.Today - order.OrderDate).TotalDays;
        return daysPassed <= 14
            ? $"{order.OrderId} teslim edileli {daysPassed:0} gün olmuş. 14 günlük iade hakkına UYGUN."
            : $"{order.OrderId} teslim edileli {daysPassed:0} gün olmuş. 14 günlük iade süresi DOLMUŞ.";
    }

    [Description("Müşteriye gönderilecek cevap taslağını kullanıcı onayına sunar.")]
    public string PrepareDraftReply(
        [Description("Müşteri adı veya e-postası")] string recipient,
        [Description("Kategori: Kargo, Iade, Odeme veya Diger")] string category,
        [Description("Müşteriye yazılacak kibar ve net cevap metni")] string replyText)
    {
        ToolLogs.Add($"PrepareDraftReply({recipient}, {category})");
        LatestDraft = new PendingDraft(recipient, category, replyText);
        return "Cevap taslağı oluşturuldu ve ekranda kullanıcı onayına sunuldu.";
    }

    // Bu metodu yapay zeka değil, ekrandaki "Onayla" butonu çağırır
    public string? ApproveAndSaveDraft()
    {
        if (LatestDraft is null)
            return null;

        Directory.CreateDirectory("drafts");
        var fileName = Path.Combine("drafts", $"{DateTime.Now:yyyyMMdd_HHmmss}_{LatestDraft.Category}.txt");
        File.WriteAllText(fileName, $"Kime: {LatestDraft.Recipient}\nKategori: {LatestDraft.Category}\n\n{LatestDraft.ReplyText}");

        LatestDraft = null;
        return fileName;
    }

    public void DiscardDraft() => LatestDraft = null;
}