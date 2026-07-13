using ChatService.Application.Dtos;
using ChatService.Domain.Message.Events;
using JasperFx.Events;
using Marten.Events.Aggregation;

namespace ChatService.Infrastructure.Projections;

public partial class MessageProjection : SingleStreamProjection<MessageDto, Guid>
{
    public MessageProjection()
    {
    }

    public MessageDto Create(IEvent<MessageCreatedEvent> @event)
    {
        return new MessageDto
        {
            Id = @event.StreamId,
            SessionId = @event.Data.SessionId,
            SenderId = @event.Data.SenderId,
            Content = @event.Data.Content,
            Role = @event.Data.Role,
            SentAt = @event.Data.SentAt,
            Version = @event.Version,
            Sources = @event.Data.Sources
        };
    }
}
