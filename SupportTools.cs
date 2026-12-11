using System.ComponentModel;
using System.Text.Json;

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

public sealed record PendingCancel(
    string OrderId,
    string CustomerName,
    string Product,
    string Reason);

public sealed record EscalationTicket(
    string OrderId,
    string Reason,
    string Urgency);

public class SupportTools
{
    private const string OrdersFile = "orders.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly Dictionary<string, OrderInfo> Orders;

    public SupportTools()
    {
        Orders = LoadOrders();
    }

    // Web arayüzünde göstermek için çalışan araçların kaydı ve bekleyen taslak
    public List<string> ToolLogs { get; } = [];
    public PendingDraft? LatestDraft { get; private set; }
    public PendingCancel? LatestCancel { get; private set; }
    public EscalationTicket? LatestEscalation { get; private set; }

    [Description("Sipariş numarasına göre sipariş ve kargo durumunu veritabanından getirir.")]
    public string GetOrderById(
        [Description("Sipariş numarası, örneğin ORD-101")] string orderId)
    {
        ToolLogs.Add($"GetOrderById({orderId})");

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"'{orderId}' numaralı sipariş sistemde bulunamadı.";

        return $"Sipariş: {order.OrderId}, Müşteri: {order.CustomerName}, Ürün: {order.Product}, Durum: {order.Status}, Sipariş Tarihi: {order.OrderDate:yyyy-MM-dd}";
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

    [Description("Henüz teslim edilmemiş bir sipariş için iptal talebi hazırlar ve kullanıcı onayına sunar.")]
    public string PrepareOrderCancel(
    [Description("Sipariş numarası, örneğin ORD-101")] string orderId,
    [Description("Müşterinin iptal nedeni")] string reason)
    {
        ToolLogs.Add($"PrepareOrderCancel({orderId})");

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"'{orderId}' numaralı sipariş bulunamadı.";

        if (order.Status.Contains("İptal", StringComparison.OrdinalIgnoreCase))
            return $"{order.OrderId} numaralı sipariş zaten iptal edilmiş.";

        if (order.IsDelivered)
            return $"{order.OrderId} teslim edildiği için iptal edilemez; bunun yerine iade süreci kontrol edilmelidir.";

        LatestCancel = new PendingCancel(order.OrderId, order.CustomerName, order.Product, reason);
        return $"{order.OrderId} için iptal talebi oluşturuldu ve ekranda kullanıcı onayına sunuldu.";
    }

    [Description("Yapay zekanın yetkisi dışındaki konularda (adres değişikliği, kırık ürün, fatura vb.) talebi insan temsilciye aktarır.")]
    public string EscalateToHuman(
        [Description("Varsa sipariş numarası, yoksa 'Belirtilmedi'")] string orderId,
        [Description("İnsan temsilciye aktarılma sebebi")] string reason,
        [Description("Aciliyet seviyesi: Dusuk, Orta veya Yuksek")] string urgency)
    {
        ToolLogs.Add($"EscalateToHuman({orderId}, {urgency})");

        Directory.CreateDirectory("escalations");
        var safeOrder = string.IsNullOrWhiteSpace(orderId) ? "Genel" : orderId.Trim();
        var fileName = Path.Combine("escalations", $"{DateTime.Now:yyyyMMdd_HHmmss}_{safeOrder}.txt");
        File.WriteAllText(fileName, $"Sipariş: {safeOrder}\nAciliyet: {urgency}\nSebep: {reason}");

        LatestEscalation = new EscalationTicket(safeOrder, reason, urgency);
        return $"Talep '{urgency}' önceliğiyle insan temsilciye aktarıldı ('{fileName}').";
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

    public string? ApproveCancel()
    {
        if (LatestCancel is null || !Orders.TryGetValue(LatestCancel.OrderId, out var order))
            return null;

        Orders[order.OrderId] = order with { Status = "İptal Edildi" };
        SaveOrders(Orders);
        var id = order.OrderId;
        LatestCancel = null;
        return $"{id} numaralı sipariş onaylandı ve 'İptal Edildi' olarak güncellendi.";
    }

    public void DiscardCancel() => LatestCancel = null;

    public void ClearTurnEscalation() => LatestEscalation = null;

    public void ClearAll()
    {
        LatestDraft = null;
        LatestCancel = null;
        LatestEscalation = null;
    }

    private static Dictionary<string, OrderInfo> LoadOrders()
    {
        if (!File.Exists(OrdersFile))
        {
            var defaults = new Dictionary<string, OrderInfo>(StringComparer.OrdinalIgnoreCase)
            {
                ["ORD-101"] = new("ORD-101", "Ayşe Yılmaz", "Kablosuz Kulaklık", "Kargoda (Tahmini teslim: Yarın)", DateTime.Today.AddDays(-2), false),
                ["ORD-102"] = new("ORD-102", "Mehmet Demir", "Mekanik Klavye", "Teslim Edildi", DateTime.Today.AddDays(-5), true),
                ["ORD-103"] = new("ORD-103", "Zeynep Kaya", "Akıllı Saat", "Teslim Edildi", DateTime.Today.AddDays(-25), true)
            };

            SaveOrders(defaults);
            return defaults;
        }

        var json = File.ReadAllText(OrdersFile);
        var list = JsonSerializer.Deserialize<List<OrderInfo>>(json) ?? [];
        return list.ToDictionary(o => o.OrderId, StringComparer.OrdinalIgnoreCase);
    }

    private static void SaveOrders(Dictionary<string, OrderInfo> orders)
    {
        var json = JsonSerializer.Serialize(orders.Values, JsonOptions);
        File.WriteAllText(OrdersFile, json);
    }
}