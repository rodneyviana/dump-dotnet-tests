namespace ScenarioHost.Fixtures;

/// <summary>Shared record used across collections, HTTP, and CoreWCF fixtures so !wselect can walk consistent field names.</summary>
public sealed record OrderRecord(Guid Id, string Name, decimal Amount);
