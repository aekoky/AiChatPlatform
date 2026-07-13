using BuildingBlocks.Contracts.LlmEvents;
using NotificationService.Application.Services;

namespace NotificationService.Application.Handlers;

public class LlmResponseGaveUpHandler
{
    public async Task HandleAsync(
        LlmResponseGaveUpEvent message,
        INotificationService notificationService,
        CancellationToken ct)
    {
        await notificationService.SendGaveUpAsync(
            message.UserId,
            message.RequestId,
            message.SessionId,
            message.Reason,
            ct);
    }
}