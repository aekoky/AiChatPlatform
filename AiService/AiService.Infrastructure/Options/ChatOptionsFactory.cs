using Microsoft.Extensions.AI;

namespace AiService.Infrastructure.Options;

/// <summary>
/// Chat options factory for different operation types.
/// Temperature tuned for reliability:
/// - Decision/Rewrite: 0 (deterministic)
/// - Summary: 0.2f (slight variety)
/// - Answer: 0.3f (reduced from 0.7f for stricter context grounding)
/// </summary>
public static class ChatOptionsFactory
{
    /// <summary>
    /// Decision making: should RAG retrieval be invoked?
    /// Temperature 0 = deterministic binary output (YES/NO).
    /// </summary>
    public static ChatOptions CreateDecisionOptions() => new()
    {
        Temperature = 0,
        TopP = 1,
        MaxOutputTokens = 4
    };

    /// <summary>
    /// Query rewriting: standalone search query from conversation.
    /// Temperature 0 = deterministic, no creative rewrites.
    /// </summary>
    public static ChatOptions CreateRewriteOptions() => new()
    {
        Temperature = 0,
        TopP = 1,
        MaxOutputTokens = 128
    };

    /// <summary>
    /// Conversation summarization: title generation.
    /// Temperature 0.2f = minimal variety while maintaining coherence.
    /// </summary>
    public static ChatOptions CreateSummaryOptions() => new()
    {
        Temperature = 0.2f,
        TopP = 1,
        MaxOutputTokens = 48
    };

    /// <summary>
    /// Final answer generation with RAG context.
    /// Temperature 0.3f (reduced from 0.7f) = stricter grounding to context.
    /// Lower temperature reduces model's tendency to hallucinate or deviate from provided context.
    /// TopP reduced to 0.9f to further constrain token selection.
    /// </summary>
    public static ChatOptions CreateAnswerOptions() => new()
    {
        Temperature = 0.3f,
        TopP = 0.9f,
        MaxOutputTokens = 800
    };
}