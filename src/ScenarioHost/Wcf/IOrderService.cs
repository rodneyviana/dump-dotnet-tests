using System.Runtime.Serialization;
using CoreWCF;

namespace ScenarioHost.Wcf;

/// <summary>CoreWCF contract mirroring the docs' proc_getObjectsByClass-style GUID/string parameter shape for !wservice exploration.</summary>
[ServiceContract(Namespace = "http://dump-dotnet-tests.local/orders")]
public interface IOrderService
{
    [OperationContract]
    OrderDetails GetOrder(Guid orderId);

    [OperationContract]
    Guid PutOrder(Guid parentId, string name, decimal amount);

    /// <summary>Deliberately slow operation so a channel/session is still open when the dump is captured.</summary>
    [OperationContract]
    OrderDetails GetOrderSlow(Guid orderId, int delaySeconds);
}

// Explicit [DataContract] Namespace/Name keeps the wire shape stable even though the client
// (System.ServiceModel) and server (CoreWCF) mirror this type in separate CLR namespaces.
[DataContract(Namespace = "http://dump-dotnet-tests.local/orders/contracts", Name = "OrderDetails")]
public sealed class OrderDetails
{
    [DataMember] public Guid OrderId { get; set; }
    [DataMember] public string CustomerName { get; set; } = string.Empty;
    [DataMember] public decimal Amount { get; set; }
    [DataMember] public DateTime CreatedUtc { get; set; }
}