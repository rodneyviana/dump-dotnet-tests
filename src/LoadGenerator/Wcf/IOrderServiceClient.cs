using System.Runtime.Serialization;
using System.ServiceModel;

namespace LoadGenerator.Wcf;

/// <summary>Client-side mirror of ScenarioHost.Wcf.IOrderService - CoreWCF (server) and System.ServiceModel (client) require separate attribute types on the same wire contract.</summary>
// Name must match the server's contract name (ScenarioHost.Wcf.IOrderService) - the default
// action strings are derived from the contract Name, not the CLR interface name.
[ServiceContract(Namespace = "http://dump-dotnet-tests.local/orders", Name = "IOrderService")]
public interface IOrderServiceClient
{
    [OperationContract]
    OrderDetails GetOrder(Guid orderId);

    [OperationContract]
    Guid PutOrder(Guid parentId, string name, decimal amount);

    [OperationContract]
    OrderDetails GetOrderSlow(Guid orderId, int delaySeconds);
}

[DataContract(Namespace = "http://dump-dotnet-tests.local/orders/contracts", Name = "OrderDetails")]
public sealed class OrderDetails
{
    [DataMember] public Guid OrderId { get; set; }
    [DataMember] public string CustomerName { get; set; } = string.Empty;
    [DataMember] public decimal Amount { get; set; }
    [DataMember] public DateTime CreatedUtc { get; set; }
}
