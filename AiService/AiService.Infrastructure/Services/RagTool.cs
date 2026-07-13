using AiService.Application.Dtos;
using AiService.Application.Services;
using AiService.Infrastructure.Extensions;
using AiService.Infrastructure.Options;
using BuildingBlocks.Contracts.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Text;

namespace AiService.Infrastructure.Services;

/// <summary>
/// RAG tool orchestrating retrieval, query rewriting, and decision-making.
/// Integrated with three-tier instruction hierarchy for stricter grounding:
/// - Confidence scoring for chunk relevance
/// - Higher relevance threshold (0.5) for production safety
/// - Markup tags ([RELEVANT]/[MODERATE_CONFIDENCE]) for binding prompts
/// - Structured source formatting for citations
/// 
/// IMPORTANT: For Ollama compatibility, system prompts are MERGED into user messages
/// rather than sent as separate ChatMessage(ChatRole.System, ...).
/// Ollama ignores system messages when sent separately, so we embed instructions
/// directly in the user message for proper instruction following.
/// 
/// NOTE: This tool performs INTERMEDIATE operations (decision, rewrite, retrieval).
/// The FINAL response generation uses the three-tier hierarchy in OllamaLlmService.
/// This separation ensures clean concerns: preparation vs generation.
/// </summary>
public class RagTool(
    [FromKeyedServices("InstructChatClient")] IChatClient chatClient,
    IRagRetrievalService retrievalService,
    IOptionsSnapshot<AiPromptOptions> options) : IRagTool
{
    /// <summary>
    /// Minimum confidence threshold for including chunks in context.
    /// </summary>
    private const double RelevanceThreshold = 0.3;

    /// <summary>
    /// High confidence threshold for marking chunks as [RELEVANT] in binding prompts.
    /// Only chunks above this score are explicitly marked for the model.
    /// </summary>
    private const double HighConfidenceThreshold = 0.7;

    /// <summary>
    /// Maximum number of chunks to include in final context.
    /// </summary>
    private const int MaxContextChunks = 2;

    /// <summary>
    /// Maximum number of chunks to retrieve before filtering.
    /// </summary>
    private const int MaxRetrievalChunks = 15;

    public async Task<bool> ShouldInvokeAsync(
        IReadOnlyList<ChatTurn> messages,
        CancellationToken ct = default)
    {
        var latestUserMessage = messages.LastOrDefault(m => m.Role == "user");

        if (latestUserMessage is null)
            return false;

        List<ChatMessage> chatMessages =
        [
            new(ChatRole.User, $"{options.Value.RagDecisionPrompt}\n\n{latestUserMessage}")
        ];
        // Decision phase with timeout
        using var decisionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        decisionCts.CancelAfter(options.Value.DecisionTimeout);

        var response = await chatClient.GetResponseAsync(
            chatMessages,
            ChatOptionsFactory.CreateDecisionOptions(),
            cancellationToken: decisionCts.Token);

        return response.Text.AsSpan().TrimStart().StartsWith("YES", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<string> BuildQueryAsync(
        IReadOnlyList<ChatTurn> messages,
        CancellationToken ct = default)
    {
        var latestQuery = messages.LastOrDefault(m => m.Role == "user")?.Content ?? string.Empty;

        if (string.IsNullOrWhiteSpace(latestQuery))
            return latestQuery;

        var history = messages
            .Where(m => m.Role == "user" || m.Role == "assistant")
            .SkipLast(1)
            .TakeLast(4)
            .ToList();

        if (history.Count == 0)
            return latestQuery;

        var chatMessages = BuildRewriteMessages(history, latestQuery);

        using var retrieveCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        retrieveCts.CancelAfter(options.Value.DecisionTimeout);

        var response = await chatClient.GetResponseAsync(
            chatMessages,
            ChatOptionsFactory.CreateRewriteOptions(),
            cancellationToken: retrieveCts.Token);

        var rewritten = response.Text?.Trim();
        return string.IsNullOrWhiteSpace(rewritten) ? latestQuery : rewritten;
    }

    public async Task<RagToolResult> ExecuteAsync(
        string userQuery,
        Guid userId,
        Guid? sessionId,
        CancellationToken ct = default)
    {
        using var retrieveCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        retrieveCts.CancelAfter(options.Value.DecisionTimeout);

        var chunks = await retrievalService.RetrieveAsync(
            userQuery,
            userId,
            sessionId,
            topK: MaxRetrievalChunks,
            retrieveCts.Token);

        // Filter chunks by relevance threshold (0.5 = strict grounding)
        var relevant = chunks
            .Where(c => c.RelevanceScore >= RelevanceThreshold)
            .DistinctBy(c => c.Content)
            .Take(MaxContextChunks)
            .ToList();

        if (relevant.Count == 0)
            return RagToolResult.Empty;

        // Build context with confidence markup
        var contextString = BuildStructuredContext(relevant);

        // Extract unique source references
        var sourceReferences = ExtractSourceReferences(relevant);

        return new RagToolResult(true, contextString, sourceReferences);
    }

    /// <summary>
    /// Builds query rewriting messages using conversation context.
    /// Merges system prompt into the conversation flow for Ollama compatibility.
    /// </summary>
    private List<ChatMessage> BuildRewriteMessages(
        IReadOnlyList<ChatTurn> history,
        string latestQuery)
    {
        var instructionPrompt = options.Value.RewritePrompt;
        List<ChatMessage> chatMessages = [
            new(ChatRole.User, instructionPrompt),
            ..history.Select(message=>message.ToChatMessage())
        ];

        // Add latest query
        chatMessages.Add(new(ChatRole.User, latestQuery));

        return chatMessages;
    }

    /// <summary>
    /// Builds structured context with confidence markup for binding prompts.
    /// Uses StringBuilder with pre-allocated capacity for efficiency.
    /// </summary>
    private string BuildStructuredContext(IReadOnlyList<DocumentChunkDto> chunks)
    {
        // Pre-calculate capacity: each chunk ~500 chars on average
        var capacity = chunks.Count * 550;
        var sb = new StringBuilder(capacity);

        foreach (var chunk in chunks)
        {
            var confidenceTag = chunk.RelevanceScore >= HighConfidenceThreshold
                ? "[RELEVANT]"
                : "[MODERATE_CONFIDENCE]";

            sb.AppendLine(confidenceTag);

            // Format source with document name for citations
            if (!string.IsNullOrWhiteSpace(chunk.FileName))
                sb.Append("Source: ").AppendLine(chunk.FileName);

            if (chunk.PageNumber.HasValue)
                sb.Append("Page: ").AppendLine(chunk.PageNumber.Value.ToString());

            sb.Append("Confidence: ").AppendLine(chunk.RelevanceScore.ToString("P0"));
            sb.AppendLine();
            sb.AppendLine(chunk.Content);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    /// <summary>
    /// Extracts unique source references from relevant chunks.
    /// Uses direct list for better performance than filtered LINQ.
    /// </summary>
    private static List<string> ExtractSourceReferences(IReadOnlyList<DocumentChunkDto> relevant)
    {
        var references = new List<string>(relevant.Count);
        var seen = new HashSet<string>();

        foreach (var chunk in relevant)
        {
            if (!string.IsNullOrWhiteSpace(chunk.FileName) && seen.Add(chunk.FileName))
            {
                references.Add(chunk.FileName);
            }
        }

        return references;
    }
}