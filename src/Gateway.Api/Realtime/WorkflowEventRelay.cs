using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.SignalR;
using Shared.Core.Contracts;
using Shared.Core.Messaging;
using Shared.Core.Serialization;

namespace Gateway.Api.Realtime;

/// <summary>Moves progress events from Service Bus to the browsers that are watching the request.</summary>
public sealed class WorkflowEventRelay(
    ServiceBusClient serviceBusClient,
    ReviewEventStore eventStore,
    IHubContext<ReviewsHub, IReviewsClient> hubContext,
    ILogger<WorkflowEventRelay> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = serviceBusClient.CreateProcessor(
            MessagingTopology.WorkflowTopic,
            MessagingTopology.GatewayUiSubscription,
            new ServiceBusProcessorOptions
            {
                AutoCompleteMessages = false,
                MaxConcurrentCalls = 4,
                PrefetchCount = 20
            });

        processor.ProcessMessageAsync += HandleMessageAsync;
        processor.ProcessErrorAsync += HandleErrorAsync;

        await processor.StartProcessingAsync(stoppingToken);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown. Let messages that are in flight finish.
        }

        await processor.StopProcessingAsync(CancellationToken.None);
    }

    private async Task HandleMessageAsync(ProcessMessageEventArgs args)
    {
        WorkflowEvent? workflowEvent;
        try
        {
            workflowEvent = JsonSerializer.Deserialize<WorkflowEvent>(args.Message.Body, AppJson.Options);
        }
        catch (JsonException ex)
        {
            // Retrying a malformed message can never succeed, so set it aside at once.
            logger.LogError(ex, "Message {MessageId} is not a valid workflow event", args.Message.MessageId);
            await args.DeadLetterMessageAsync(args.Message, "InvalidJson", ex.Message, args.CancellationToken);
            return;
        }

        if (workflowEvent is not null)
        {
            eventStore.Append(workflowEvent);
            await hubContext.Clients
                .Group(ReviewsHub.GroupName(workflowEvent.RequestId))
                .WorkflowEventReceived(workflowEvent);
        }

        await args.CompleteMessageAsync(args.Message, args.CancellationToken);
    }

    private Task HandleErrorAsync(ProcessErrorEventArgs args)
    {
        logger.LogError(args.Exception, "Service Bus error during {Source} on {Entity}", args.ErrorSource, args.EntityPath);
        return Task.CompletedTask;
    }
}