using BuildingBlocks.Contracts.DocumentEvents;
using DocumentService.Application.Services;
using DocumentService.Application.ValueObjects;

namespace DocumentService.Application.Handlers;

public class DocumentIndexedHandler
{
    public async Task Handle(
        DocumentIndexedEvent message,
        IDocumentRepository repository,
        CancellationToken ct)
    {
        await repository.UpdateStatusAsync(
            message.DocumentId,
            DocumentStatus.Indexed,
            message.ChunkCount,
            errorMessage: null,
            ct);
    }
}
