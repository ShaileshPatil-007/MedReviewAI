using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Shared.Core.Contracts;
using Shared.Core.Serialization;

namespace Shared.Core.Messaging;

/// <summary>Builds every message on the workflow topic, so subjects and IDs are always consistent.</summary>
public static class WorkflowMessages
{
    public static ServiceBusMessage Progress(WorkflowEvent workflowEvent) =>
        Create(workflowEvent, workflowEvent.EventId.ToString("D"), MessagingTopology.WorkflowProgressSubject);

    /// <summary>
    /// The message ID is derived from the request, not random. If ingestion runs twice for one
    /// document, duplicate detection on the topic drops the second message.
    /// </summary>
    public static ServiceBusMessage Ingested(RequestIngested ingested) =>
        Create(ingested, $"ingested-{ingested.RequestId:D}", MessagingTopology.RequestIngestedSubject);

    private static ServiceBusMessage Create<T>(T body, string messageId, string subject) =>
        new(JsonSerializer.SerializeToUtf8Bytes(body, AppJson.Options))
        {
            MessageId = messageId,
            Subject = subject,
            ContentType = "application/json"
        };
}

