using ChatService.Application.Dtos;
using ChatService.Domain.Message.Events;
using ChatService.Domain.Session.Events;
using JasperFx.Events;
using Marten;
using Marten.Events.Projections;

namespace ChatService.Infrastructure.Projections;

public partial class ConversationProjection : MultiStreamProjection<ConversationDto, Guid>
{
    public ConversationProjection()
    {
        Identity<SessionCreatedEvent>(x => x.Id);
        Identity<MessageCreatedEvent>(x => x.SessionId);
        Identity<SessionDeletedEvent>(x => x.Id);
        Identity<SessionSummaryUpdatedEvent>(x => x.Id);
        Identity<SessionTitleUpdatedEvent>(x => x.Id);
    }
    public override ConversationDto? Evolve(ConversationDto? snapshot, Guid id, IEvent e)
    {
        switch (e.Data) {
            case SessionCreatedEvent sessionCreatedEvent:
                return ConversationProjectionLogic.Handle(sessionCreatedEvent);
            case MessageCreatedEvent messageCreatedEvent:
                return ConversationProjectionLogic.Handle(messageCreatedEvent, snapshot!);
            case SessionDeletedEvent sessionDeletedEvent:
                return ConversationProjectionLogic.Handle(snapshot!);
            case SessionSummaryUpdatedEvent sessionSummaryUpdatedEvent:
                return ConversationProjectionLogic.Handle(sessionSummaryUpdatedEvent, snapshot!);
            case SessionTitleUpdatedEvent sessionTitleUpdatedEvent:
                return ConversationProjectionLogic.Handle(sessionTitleUpdatedEvent, snapshot!);
            default:
                throw new ArgumentOutOfRangeException(nameof(e), $"Unhandled event type: {e.Data.GetType().Name}");
        }
    }

}
