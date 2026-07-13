using BuildingBlocks.Contracts.LlmEvents;
using NotificationService.Application.Services;

namespace NotificationService.Application.Handlers;

public class LlmResponseCompletedHandler
{
    public async Task HandleAsync(
        LlmResponseCompletedEvent message,
        INotificationService notificationService,
        CancellationToken ct)
    {
        await notificationService.SendCompletedAsync(
            message.UserId,
            message.RequestId,
            message.SessionId,
            message.Sources,
            ct);
    }
}