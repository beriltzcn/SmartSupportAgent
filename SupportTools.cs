using System.ComponentModel;

namespace SmartSupportAgent;

public sealed record OrderInfo(
    string OrderId,
    string CustomerName,
    string Product,
    string Status,
    DateTime OrderDate,
    bool IsDelivered);

public class SupportTools
{
    private static readonly Dictionary<string, OrderInfo> Orders =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["ORD-101"] = new("ORD-101", "Ayşe Yılmaz", "Kablosuz Kulaklık",
                "Kargoda (Tahmini teslim: Yarın)", DateTime.Today.AddDays(-2), false),
            ["ORD-102"] = new("ORD-102", "Mehmet Demir", "Mekanik Klavye",
                "Teslim Edildi", DateTime.Today.AddDays(-5), true),
            ["ORD-103"] = new("ORD-103", "Zeynep Kaya", "Akıllı Saat",
                "Teslim Edildi", DateTime.Today.AddDays(-25), true)
        };

    [Description("Sipariş numarasına göre sipariş ve kargo durumunu veritabanından getirir.")]
    public string GetOrderById(
        [Description("Sipariş numarası, örneğin ORD-101")] string orderId)
    {
        Console.WriteLine($"[ARAÇ ÇALIŞTI] GetOrderById({orderId})");

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"'{orderId}' numaralı sipariş sistemde bulunamadı.";

        return $"Sipariş: {order.OrderId}, Müşteri: {order.CustomerName}," +
            $"Ürün: {order.Product}, Durum: {order.Status}, Tarih: {order.OrderDate:yyyy-MM-dd}"; 
    }

    [Description("Bir siparişin 14 günlük iade süresine uygun olup olmadığını kontrol eder.")]
    public string CheckReturnEligibility(
        [Description("Sipariş numarası, örneğin ORD-102")] string orderId)
    {
        Console.WriteLine($"[ARAÇ ÇALIŞTI]")
            CheckReturnEligibility({ orderId});

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"'{orderId}' numaralı sipariş bulunamadı.";
    }
}