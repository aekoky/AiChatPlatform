using BuildingBlocks.Contracts.DocumentEvents;
using DocumentIngestion.Application.Services;

namespace DocumentIngestion.Application.Handlers;

public class DocumentDeletedHandler
{
    public async Task Handle(
        DocumentDeletedEvent message,
        IVectorStoreRepository vectorStore,
        CancellationToken ct)
    {
        await vectorStore.DeleteChunksAsync(message.DocumentId, ct);
    }
}