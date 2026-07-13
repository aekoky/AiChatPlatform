using BuildingBlocks.Contracts.DocumentEvents;
using DocumentService.Application.Services;
using DocumentService.Application.ValueObjects;

namespace DocumentService.Application.Handlers;

public class DocumentIndexingFailedHandler
{
    public async Task Handle(
        DocumentIndexingFailedEvent message,
        IDocumentRepository repository,
        CancellationToken ct)
    {
        await repository.UpdateStatusAsync(
            message.DocumentId,
            DocumentStatus.Failed,
            chunkCount: null,
            message.Reason,
            ct);
    }
}