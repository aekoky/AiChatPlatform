using ChatService.Application.Dtos;
using ChatService.Domain.Message.Events;
using ChatService.Domain.Session.Events;

namespace ChatService.Infrastructure.Projections;

public static class ConversationProjectionLogic
{
    public static ConversationDto? Handle(SessionCreatedEvent @event)
    {
        return new ConversationDto
        {
            Id = @event.Id,
            UserId = @event.UserId,
            Title = @event.Title,
            StartedAt = @event.StartedAt,
            LastActivityAt = @event.LastActivityAt,
            Summary = string.Empty,
            Metadata = new ConversationMetadataDto
            {
                SessionVersion = 1,
                MessageVersion = 0
            }
        };
    }

    public static ConversationDto? Handle(SessionSummaryUpdatedEvent @event, ConversationDto? current)
    {
        if (current is null) return null;

        current.Metadata.SessionVersion++;
        return current with
        {
            Summary = @event.Summary,
            LastActivityAt = @event.UpdatedAt
        };
    }

    public static ConversationDto? Handle(SessionTitleUpdatedEvent @event, ConversationDto? current)
    {
        if (current is null) return null;

        current.Metadata.SessionVersion++;
        return current with
        {
            Title = @event.Title,
            LastActivityAt = DateTime.UtcNow
        };
    }

    public static ConversationDto? Handle(MessageCreatedEvent @event, ConversationDto? current)
    {
        if (current is null) return null;

        current.Metadata.MessageVersion++;
        return current with
        {
            LastActivityAt = @event.SentAt,
        };
    }

    public static ConversationDto? Handle(ConversationDto? current)
    {
        if (current is null) return null;

        return current with
        {
            LastActivityAt = DateTime.UtcNow,
            Closed = true
        };
    }
}