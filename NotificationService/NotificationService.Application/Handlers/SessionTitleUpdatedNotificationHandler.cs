using BuildingBlocks.Contracts.SessionEvents;
using NotificationService.Application.Services;

namespace NotificationService.Application.Handlers;

public class SessionTitleUpdatedNotificationHandler
{
    public async Task Handle(
        SessionTitleUpdatedNotificationEvent message,
        INotificationService notificationService,
        CancellationToken ct)
        => await notificationService.SendTitleUpdatedAsync(message.UserId, message.SessionId, message.NewTitle, ct);
}
