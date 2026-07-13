using AiService.Application.Dtos;
using AiService.Application.Services;
using AiService.Infrastructure.Extensions;
using AiService.Infrastructure.Options;
using BuildingBlocks.Contracts.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Runtime.CompilerServices;
using System.Text;

namespace AiService.Infrastructure.Services;

/// <summary>
/// Ollama-optimized RAG generation with deterministic instruction hierarchy.
/// 
/// Strategy:
/// 1. TIER 1 (Binding): System message with hard constraints (MERGED into user message for Ollama)
/// 2. TIER 2 (Structured): RAG context as XML blocks
/// 3. TIER 3 (Fallback): Conversation history (original messages)
/// 
/// OLLAMA FIX: System prompts are EMBEDDED in user messages, not sent as separate ChatMessage objects.
/// Ollama models ignore separate system messages, so binding instructions are merged into content.
/// This ensures Ollama prioritizes grounding rules over general knowledge.
/// </summary>
public class OllamaLlmService(
    [FromKeyedServices("BaseChatClient")] IChatClient chatClient,
    IOptionsSnapshot<AiPromptOptions> promptOptions) : ILlmService
{
    private AiPromptOptions Prompts => promptOptions.Value;

    public async IAsyncEnumerable<string> GenerateAsync(
        IReadOnlyList<ChatTurn> messages,
        RagToolResult? ragResult = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var isRagMode = ragResult is { Success: true } && !string.IsNullOrWhiteSpace(ragResult.ContextString);

        // TIER 1: Binding system instruction - MERGED into first user message for Ollama
        var bindingPrompt = isRagMode
            ? Prompts.RagBindingSystemPrompt
            : Prompts.GeneralKnowledgeSystemPrompt;

        // TIER 2: Structured RAG context (if available)
        var structuredContext = isRagMode
            ? string.Format(Prompts.ContextBlockTemplate, ragResult!.ContextString)
            : null;

        // Build message list with binding rules embedded
        var chatMessages = BuildOllamaMessages(messages, bindingPrompt, structuredContext);

        await foreach (var update in chatClient.GetStreamingResponseAsync(
            chatMessages, 
            ChatOptionsFactory.CreateAnswerOptions(), 
            cancellationToken: ct))
        {
            if (!string.IsNullOrEmpty(update.Text))
                yield return update.Text;
        }
    }

    /// <summary>
    /// Builds message list optimized for Ollama's instruction following.
    /// Merges binding rules into the first user message to ensure Ollama processes them.
    /// </summary>
    private List<ChatMessage> BuildOllamaMessages(
        IReadOnlyList<ChatTurn> messages,
        string bindingPrompt,
        string? structuredContext)
    {
        var chatMessages = new List<ChatMessage>(messages.Count + 2);
        
        // Find the first user message index
        var firstUserMessageIndex = FindFirstUserMessageIndex(messages);

        if (firstUserMessageIndex == -1)
        {
            // No user message found - start with binding rules
            chatMessages.Add(new(ChatRole.User, bindingPrompt));
            return chatMessages;
        }

        // Add all messages BEFORE the first user message (if any)
        for (int i = 0; i < firstUserMessageIndex; i++)
        {
            chatMessages.Add(messages[i].ToChatMessage());
        }

        // Build and add the first user message with embedded binding rules
        var firstUserContent = BuildFirstUserMessage(
            messages[firstUserMessageIndex],
            bindingPrompt,
            structuredContext);
        
        chatMessages.Add(new(ChatRole.User, firstUserContent));

        // TIER 3: Add all remaining messages after the first user message
        for (int i = firstUserMessageIndex + 1; i < messages.Count; i++)
        {
            chatMessages.Add(messages[i].ToChatMessage());
        }

        return chatMessages;
    }

    /// <summary>
    /// Builds the first user message with binding rules and context embedded.
    /// </summary>
    private string BuildFirstUserMessage(
        ChatTurn firstUserMessage,
        string bindingPrompt,
        string? structuredContext)
    {
        // Pre-calculate capacity to minimize allocations
        var bindingLength = bindingPrompt.Length;
        var contextLength = structuredContext?.Length ?? 0;
        var userMessageLength = firstUserMessage.Content.Length;
        var capacity = bindingLength + contextLength + userMessageLength + 32; // Extra for newlines

        var sb = new StringBuilder(capacity);
        
        // TIER 1: Embed binding rules
        sb.AppendLine(bindingPrompt);
        sb.AppendLine();

        // TIER 2: Add structured context if available
        if (!string.IsNullOrWhiteSpace(structuredContext))
        {
            sb.AppendLine(structuredContext);
            sb.AppendLine();
        }

        // Add the actual first user message
        sb.Append(firstUserMessage.Content);

        return sb.ToString();
    }

    /// <summary>
    /// Helper method to find the first user message index in a message list.
    /// Uses direct loop for efficiency with IReadOnlyList.
    /// </summary>
    private static int FindFirstUserMessageIndex(IReadOnlyList<ChatTurn> messages)
    {
        for (int i = 0; i < messages.Count; i++)
        {
            if (messages[i].Role == "user")
                return i;
        }
        return -1;
    }

    public async Task<string> SummarizeAsync(
        IReadOnlyList<ChatTurn> messages,
        CancellationToken ct = default)
    {
        if (messages.Count == 0)
            return string.Empty;

        var summaryPrompt = Prompts.SummarizeConversationPrompt;
        var firstUserMessageIndex = FindFirstUserMessageIndex(messages);

        var chatMessages = new List<ChatMessage>(messages.Count + 1);

        // Add messages before first user message
        for (int i = 0; i < firstUserMessageIndex; i++)
        {
            chatMessages.Add(messages[i].ToChatMessage());
        }

        if (firstUserMessageIndex == -1)
        {
            // No user message found
            chatMessages.Add(new(ChatRole.User, summaryPrompt));
            for (int i = 0; i < messages.Count; i++)
            {
                chatMessages.Add(messages[i].ToChatMessage());
            }
        }
        else
        {
            // Merge prompt with first user message
            var mergedContent = $"{summaryPrompt}\n\n{messages[firstUserMessageIndex].Content}";
            chatMessages.Add(new(ChatRole.User, mergedContent));

            // Add messages after first user message
            for (int i = firstUserMessageIndex + 1; i < messages.Count; i++)
            {
                chatMessages.Add(messages[i].ToChatMessage());
            }
        }

        var response = await chatClient.GetResponseAsync(
            chatMessages, 
            ChatOptionsFactory.CreateSummaryOptions(), 
            cancellationToken: ct);
        
        return response.Text.Trim();
    }
}