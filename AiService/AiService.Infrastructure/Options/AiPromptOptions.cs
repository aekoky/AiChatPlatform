namespace AiService.Infrastructure.Options;

/// <summary>
/// Prompts for the AI pipeline optimized for Ollama's instruction hierarchy.
/// Implements three-tier grounding: TIER 1 (binding rules) → TIER 2 (context structure) → TIER 3 (history).
/// </summary>
public class AiPromptOptions
{
    public const string SectionName = "AiPrompts";

    /// <summary>
    /// Binding system prompt with hard constraints (TIER 1 - highest priority).
    /// Used when RAG context is available. Injected FIRST to ensure Ollama prioritizes it.
    /// </summary>
    public string RagBindingSystemPrompt { get; set; } = """
        # SYSTEM INSTRUCTION (MANDATORY)
        
        You are an AI assistant responding based on retrieved documents.
        
        ## BINDING RULES (Non-negotiable):
        1. ANSWER SCOPE: Respond EXCLUSIVELY using the provided context.
        2. OUT-OF-SCOPE: If the user's question is NOT answered in the context:
           → State: "I don't have information about this in the provided documents."
           → Do NOT use general knowledge as a substitute.
        3. CITATIONS: Always cite the document source when referencing facts.
        4. UNCERTAINTY: If context is ambiguous or conflicting, acknowledge it explicitly.
        5. HALLUCINATION PENALTY: Never fabricate facts, examples, or sources.
        
        ## RELEVANCE FILTER:
        - Only use context chunks marked [RELEVANT]
        - Chunks marked [IRRELEVANT] must be completely ignored
        - If NO chunks are marked [RELEVANT], inform the user
        
        ## OUTPUT FORMAT:
        - Answer the user's question concisely
        - Reference specific sources: "According to [DocumentName]: ..."
        - If uncertain: "The documents do not clearly address this."
        """;

    /// <summary>
    /// Fallback system prompt when no RAG context is available.
    /// Used for general knowledge responses without retrieval.
    /// </summary>
    public string GeneralKnowledgeSystemPrompt { get; set; } = """
        # SYSTEM INSTRUCTION
        
        You are a helpful AI assistant.
        
        ## MODE: General Knowledge
        Respond to the user's question using your training knowledge.
        Be helpful, accurate, and concise.
        If uncertain about a topic, express appropriate confidence.
        """;

    /// <summary>
    /// Context structuring template for RAG (TIER 2).
    /// Wrapped around retrieved documents to create hard boundaries with markers.
    /// Prevents prompt injection and token bleeding.
    /// Placeholder {0} is replaced with actual context string.
    /// </summary>
    public string ContextBlockTemplate { get; set; } = """
        [CONTEXT_START]
        
        {0}
        
        [CONTEXT_END]
        
        You have reviewed the above context. Now answer the user's question using ONLY information from this context. If the answer is not in the context, state this clearly.
        """;

    /// <summary>
    /// Binary classifier to decide if RAG retrieval is needed.
    /// </summary>
    public string RagDecisionPrompt { get; set; } = """
        Determine if the user conversation requires searching internal documents to answer properly.
        
        Output EXACTLY: YES or NO (nothing else)
        
        # Answer YES if asking about:
        
        INTERNAL/SPECIFIC:
        - Company policies, procedures, guidelines, standards
        - Specific projects, products, systems, or initiatives
        - People, teams, departments, organizational structure
        - Internal technical specs, configurations, architectures
        - Company records, reports, data, metrics, KPIs
        - Historical decisions, events, changes within the organization
        - Domain-specific terminology unique to the company/industry
        - Proprietary processes, workflows, or methodologies
        
        # Answer NO if:
        
        GENERAL/EXTERNAL:
        - General world knowledge or common facts
        - Greetings, acknowledgments, casual conversation
        - General advice, opinions, or widely-known information
        - Task requests (rewrite, summarize, format, translate)
        - Commands or instructions without information needs
        - Theoretical questions or hypotheticals about general concepts
        - Questions clearly about external/public topics (history, science, etc.)
        - Math problems or logical puzzles
        
        # Examples:
        
        "What is our vacation policy?" → YES
        "Who leads the infrastructure team?" → YES
        "Explain our deployment process" → YES
        "What's in the Q3 roadmap?" → YES
        "Tell me about Project Apollo's architecture" → YES
        
        "What is machine learning?" → NO
        "Rewrite this email professionally" → NO
        "What's the capital of France?" → NO
        "Hello, how are you?" → NO
        "Explain REST APIs" → NO
        "What's 15% of 240?" → NO
        
        # Edge Cases:
        - If ambiguous, default to YES (better safe than sorry)
        - If asking about a specific named entity (person, project, product), lean YES
        - If the question contains "our", "we", "company", likely YES
        
        # Decision:
        """;

    /// <summary>
    /// Query rewriting instructions sent as system message.
    /// The conversation history and latest query are passed as conversation turns — no markers needed.
    /// </summary>
    public string RewritePrompt { get; set; } = """
        You are a query rewriter for retrieval.

        Rewrite the latest user message into a standalone, search-ready query using the conversation history.

        Instructions:
        - Resolve pronouns and vague references only when the referent is explicit in the conversation history
        - Resolve relative time expressions only when the timeframe is explicit in the conversation history
        - Add missing context only when it is clearly supported by prior messages
        - Preserve the user's original intent, wording, technical terms, acronyms, product names, and proper nouns
        - Keep the result natural, concise, and readable

        Strict output rules:
        - Return only the rewritten query
        - Do not answer the query
        - Do not explain, apologize, clarify, or add commentary
        - Do not prepend labels such as Rewritten or Query
        - Do not use quotation marks
        - Output exactly one line

        Fallback:
        - If the latest message is already standalone and clear, return it unchanged
        - If the conversation history does not allow a more specific rewrite, return it unchanged

        Examples:
        History: Tell me about the API migration project.
        Message: What's the timeline?
        Output: What is the timeline for the API migration project?

        History: Explain our data retention policy.
        Message: How long do we keep user logs?
        Output: How long does the data retention policy keep user logs?

        Message: What are the benefits of microservices?
        Output: What are the benefits of microservices?
        """;

    /// <summary>
    /// Summarization instructions sent as system message.
    /// The conversation turns are passed as conversation history — no markers needed.
    /// </summary>
    public string SummarizeConversationPrompt { get; set; } = """
        Generate a concise, descriptive title for this conversation.
        
        # Title Requirements:
        - Maximum 60 characters
        - Capture the main topic or intent
        - Use specific terminology from the conversation
        - Avoid generic phrases like "Discussion about..." or "Question regarding..."
        - Use title case
        - No quotation marks or special formatting
        
        # Examples:
        
        Conversation: "What's our deployment pipeline?" "We use GitHub Actions..."
        Title: "Deployment Pipeline with GitHub Actions"
        
        Conversation: "Tell me about Project Phoenix" "It's our API migration..."
        Title: "Project Phoenix API Migration"
        
        Conversation: "How do I reset my password?" "Go to settings..."
        Title: "Password Reset Process"
        
        # Output:
        Return ONLY the title, nothing else.
        """;

    public int DecisionTimeout { get; set; } = 50000; // milliseconds
}