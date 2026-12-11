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

    // Logs of executed tools and pending human-in-the-loop actions for the Web UI
    public List<string> ToolLogs { get; } = [];
    public PendingDraft? LatestDraft { get; private set; }
    public PendingCancel? LatestCancel { get; private set; }
    public EscalationTicket? LatestEscalation { get; private set; }

    [Description("Retrieves order and shipping status from the database by order ID.")]
    public string GetOrderById(
        [Description("The order ID, e.g., ORD-101")] string orderId)
    {
        ToolLogs.Add($"GetOrderById({orderId})");

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"Order '{orderId}' was not found in the system.";

        return $"Order: {order.OrderId}, Customer: {order.CustomerName}, Product: {order.Product}, Status: {order.Status}, Order Date: {order.OrderDate:yyyy-MM-dd}";
    }

    [Description("Checks whether a delivered order is eligible under the 14-day return policy.")]
    public string CheckReturnEligibility(
        [Description("The order ID, e.g., ORD-102")] string orderId)
    {
        ToolLogs.Add($"CheckReturnEligibility({orderId})");

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"Order '{orderId}' was not found.";

        if (!order.IsDelivered)
            return $"{order.OrderId} has not been delivered yet, so cancellation or delivery wait should be used instead of a return.";

        var daysPassed = (DateTime.Today - order.OrderDate).TotalDays;
        return daysPassed <= 14
            ? $"{order.OrderId} was delivered {daysPassed:0} days ago. ELIGIBLE under the 14-day return policy."
            : $"{order.OrderId} was delivered {daysPassed:0} days ago. The 14-day return window has EXPIRED.";
    }

    [Description("Prepares a customer reply draft and submits it for human approval.")]
    public string PrepareDraftReply(
        [Description("Customer name or email address")] string recipient,
        [Description("Category: Shipping, Return, Billing, or Other")] string category,
        [Description("Polite and clear reply message for the customer")] string replyText)
    {
        ToolLogs.Add($"PrepareDraftReply({recipient}, {category})");
        LatestDraft = new PendingDraft(recipient, category, replyText);
        return "Reply draft created and submitted for user approval in the UI.";
    }

    [Description("Prepares a cancellation request for an undelivered order and submits it for human approval.")]
    public string PrepareOrderCancel(
        [Description("The order ID, e.g., ORD-101")] string orderId,
        [Description("The customer's reason for cancellation")] string reason)
    {
        ToolLogs.Add($"PrepareOrderCancel({orderId})");

        if (!Orders.TryGetValue(orderId.Trim(), out var order))
            return $"Order '{orderId}' was not found.";

        if (order.Status.Contains("Cancelled", StringComparison.OrdinalIgnoreCase))
            return $"Order {order.OrderId} has already been cancelled.";

        if (order.IsDelivered)
            return $"Order {order.OrderId} has already been delivered and cannot be cancelled; check return eligibility instead.";

        LatestCancel = new PendingCancel(order.OrderId, order.CustomerName, order.Product, reason);
        return $"Cancellation request for {order.OrderId} created and submitted for user approval in the UI.";
    }

    [Description("Escalates requests outside the AI agent's authority (address changes, damaged items, billing issues, etc.) to a human agent.")]
    public string EscalateToHuman(
        [Description("Order ID if available, otherwise 'Not specified'")] string orderId,
        [Description("Reason for escalating to a human agent")] string reason,
        [Description("Urgency level: Low, Medium, or High")] string urgency)
    {
        ToolLogs.Add($"EscalateToHuman({orderId}, {urgency})");

        Directory.CreateDirectory("escalations");
        var safeOrder = string.IsNullOrWhiteSpace(orderId) ? "General" : orderId.Trim();
        var fileName = Path.Combine("escalations", $"{DateTime.Now:yyyyMMdd_HHmmss}_{safeOrder}.txt");
        File.WriteAllText(fileName, $"Order: {safeOrder}\nUrgency: {urgency}\nReason: {reason}");

        LatestEscalation = new EscalationTicket(safeOrder, reason, urgency);
        return $"Ticket escalated to a human agent with '{urgency}' urgency ('{fileName}').";
    }

    // --- Called by UI buttons only (not exposed as AI tools) ---

    public string? ApproveAndSaveDraft()
    {
        if (LatestDraft is null)
            return null;

        Directory.CreateDirectory("drafts");
        var fileName = Path.Combine("drafts", $"{DateTime.Now:yyyyMMdd_HHmmss}_{LatestDraft.Category}.txt");
        File.WriteAllText(fileName, $"To: {LatestDraft.Recipient}\nCategory: {LatestDraft.Category}\n\n{LatestDraft.ReplyText}");

        LatestDraft = null;
        return fileName;
    }

    public void DiscardDraft() => LatestDraft = null;

    public string? ApproveCancel()
    {
        if (LatestCancel is null || !Orders.TryGetValue(LatestCancel.OrderId, out var order))
            return null;

        Orders[order.OrderId] = order with { Status = "Cancelled" };
        SaveOrders(Orders);

        var id = order.OrderId;
        LatestCancel = null;
        return $"Order {id} cancellation approved and status updated to 'Cancelled'.";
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
                ["ORD-101"] = new("ORD-101", "Alice Johnson", "Wireless Headphones", "In Transit (Estimated delivery: Tomorrow)", DateTime.Today.AddDays(-2), false),
                ["ORD-102"] = new("ORD-102", "Bob Smith", "Mechanical Keyboard", "Delivered", DateTime.Today.AddDays(-5), true),
                ["ORD-103"] = new("ORD-103", "Claire Davis", "Smart Watch", "Delivered", DateTime.Today.AddDays(-25), true)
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
