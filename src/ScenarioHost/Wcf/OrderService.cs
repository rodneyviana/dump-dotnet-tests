using ScenarioHost.Fixtures;

namespace ScenarioHost.Wcf;

/// <summary>CoreWCF service implementation backed by the same shared order dictionary the HTTP endpoints use.</summary>
public sealed class OrderService : IOrderService
{
    private readonly CollectionsFixtures _collections;

    public OrderService(CollectionsFixtures collections)
    {
        _collections = collections;
    }

    public OrderDetails GetOrder(Guid orderId)
    {
        if (_collections.OrderDictionary.TryGetValue(orderId, out var record))
        {
            return ToDetails(record);
        }

        return ToDetails(new OrderRecord(orderId, "Unknown", 0m));
    }

    public Guid PutOrder(Guid parentId, string name, decimal amount)
    {
        var id = Guid.NewGuid();
        _collections.OrderDictionary[id] = new OrderRecord(id, name, amount);
        return id;
    }

    public OrderDetails GetOrderSlow(Guid orderId, int delaySeconds)
    {
        Thread.Sleep(TimeSpan.FromSeconds(Math.Clamp(delaySeconds, 0, 120)));
        return GetOrder(orderId);
    }

    private static OrderDetails ToDetails(OrderRecord record) => new()
    {
        OrderId = record.Id,
        CustomerName = record.Name,
        Amount = record.Amount,
        CreatedUtc = DateTime.UtcNow,
    };
}
