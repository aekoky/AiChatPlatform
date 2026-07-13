using BuildingBlocks.Contracts.LlmEvents;
using NotificationService.Application.Services;

namespace NotificationService.Application.Handlers;

public class LlmResponseRetryingHandler
{
    public async Task HandleAsync(
        LlmResponseRetryingEvent message,
        INotificationService notificationService,
        CancellationToken ct)
    {
        await notificationService.SendRetryingAsync(
            message.UserId,
            message.RequestId,
            message.SessionId,
            ct);
    }
}
