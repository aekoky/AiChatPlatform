using BuildingBlocks.Core;
using ChatService.Domain.Message.Events;
using ChatService.Domain.ValueObjects;

namespace ChatService.Domain.Message;

public class MessageAggregate : BaseAggregate
{
    public Guid SenderId { get; private set; }

    public Guid SessionId { get; set; }

    public string Content { get; private set; } = string.Empty;

    public MessageRole Role { get; set; }

    public DateTime SentAt { get; private set; }

    public IReadOnlyList<string> Sources { get; private set; } = [];

    public MessageAggregate()
    {
    }

    public static MessageAggregate Create(Guid id, Guid sessionId, Guid senderId, string content, MessageRole role, IReadOnlyList<string>? sources = null)
    {
        if (id == Guid.Empty) throw new DomainException("Message id cannot be empty.");
        if (senderId == Guid.Empty) throw new DomainException("Sender id cannot be empty.");
        if (string.IsNullOrWhiteSpace(content)) throw new DomainException("Content cannot be empty.");

        var message = new MessageAggregate();

        var @event = MessageCreatedEvent.Create(id, sessionId, senderId, content, role, sources);
        message.ApplyAndEnqueue(@event, e => message.Apply((MessageCreatedEvent)e));

        return message;
    }

    private void Apply(MessageCreatedEvent @event)
    {
        Id = @event.Id;
        SenderId = @event.SenderId;
        SessionId = @event.SessionId;
        Content = @event.Content;
        Role = @event.Role;
        SentAt = @event.SentAt;
        Sources = @event.Sources;

        Version++;
    }
}
