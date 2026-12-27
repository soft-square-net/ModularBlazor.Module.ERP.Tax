using System.Text.Json;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Tax.UseCases.Returns;

namespace ModularBlazor.Module.ERP.Tax.IntegrationTests.Data;

/// <summary>Keeps what a handler published, as the platform's bus would be given it.</summary>
public sealed class RecordingEvents : IIntegrationEvents
{
    public List<(string Type, object Data, string Subject)> Sent { get; } = [];

    public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
    {
        Sent.Add((type, data, subject));
        return new IntegrationEnvelope(Guid.NewGuid(), type, "t", subject, DateTimeOffset.UnixEpoch, "x", "erp-tax", JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));
    }

    public IReadOnlyList<ReturnFiled> Filed => [.. Sent.Where(s => s.Type == "erp-tax.return-filed.v1").Select(s => (ReturnFiled)s.Data)];
}
