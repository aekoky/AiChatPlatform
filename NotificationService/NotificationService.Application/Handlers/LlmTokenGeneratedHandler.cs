using BuildingBlocks.Contracts.LlmEvents;
using NotificationService.Application.Services;

namespace NotificationService.Application.Handlers;

public class LlmTokensGeneratedHandler
{
    public async Task HandleAsync(
        LlmTokensGeneratedEvent message,
        INotificationService notificationService,
        CancellationToken ct)
    {
        await notificationService.SendTokenAsync(
            message.UserId,
            message.RequestId,
            message.SessionId,
            message.Token,
            ct);
    }
}