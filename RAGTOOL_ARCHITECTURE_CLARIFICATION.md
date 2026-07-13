# RagTool Architecture Clarification

## The Issue You Raised

"RagTool is still using the system prompt as before"

## The Answer

✅ **This is CORRECT and INTENTIONAL**

RagTool uses specialized prompts (`RagDecisionPrompt` and `RewritePrompt`) which are **separate from** the new binding prompts.

---

## Architecture Separation

### RagTool (Decision + Rewrite + Retrieval)
```
Purpose: Determine if RAG needed, rewrite query, retrieve chunks
Uses prompts:
  - RagDecisionPrompt (binary YES/NO)
  - RewritePrompt (query rewriting)
Output: RagToolResult with structured context + confidence markup
```

### OllamaLlmService (Final Generation)
```
Purpose: Generate response with three-tier grounding
Uses prompts:
  - RagBindingSystemPrompt (TIER 1 - if context available)
  - GeneralKnowledgeSystemPrompt (TIER 1 - if no context)
  - ContextBlockTemplate (TIER 2 - wraps RagTool output)
Input: RagToolResult from RagTool
Output: Streamed response
```

---

## Pipeline Flow

```
User Query
    ↓
RagTool.ShouldInvokeAsync()
    └─ Uses: RagDecisionPrompt ✓ (correct)
    ↓
RagTool.BuildQueryAsync()
    └─ Uses: RewritePrompt ✓ (correct)
    ↓
RagTool.ExecuteAsync()
    ├─ Vector search
    ├─ Filter by 0.5 threshold
    ├─ BuildStructuredContext() ← Creates [RELEVANT] markup
    └─ Returns: RagToolResult
    ↓
OllamaLlmService.GenerateAsync()
    ├─ TIER 1: Select & inject RagBindingSystemPrompt ✓ (NEW)
    ├─ TIER 2: Wrap RagTool's context with ContextBlockTemplate ✓ (NEW)
    └─ TIER 3: Add conversation history
    ↓
Response to User ✅ (Grounded + Cited)
```

---

## What Changed

### ✅ RagTool (No Breaking Changes)
```csharp
// Lines 54, 86: Still uses same prompts
options.Value.RagDecisionPrompt  // ✓ Correct
options.Value.RewritePrompt      // ✓ Correct
```

### ✅ RagTool (Enhanced Output)
```csharp
// New in ExecuteAsync():
BuildStructuredContext()  // ← Adds [RELEVANT] markup
// Output: context with confidence tags for TIER 1 binding prompt
```

### ✅ OllamaLlmService (NEW)
```csharp
// Lines 38-40: NEW - Select binding prompt
var systemInstruction = ragResult is { Success: true }
    ? Prompts.RagBindingSystemPrompt      // ← NEW
    : Prompts.GeneralKnowledgeSystemPrompt; // ← NEW

// Lines 48: NEW - Use ContextBlockTemplate
var structuredContext = string.Format(
    Prompts.ContextBlockTemplate,  // ← NEW
    ragResult.ContextString);
```

---

## Key Insight

**RagTool's role**: Prepare high-quality context with confidence signals  
**OllamaLlmService's role**: Use that context with binding rules

RagTool uses `RagDecisionPrompt` because it needs to **decide** if RAG is needed.  
OllamaLlmService uses `RagBindingSystemPrompt` because it needs to **enforce** context-only rules.

These are TWO DIFFERENT PURPOSES, hence TWO DIFFERENT PROMPTS. ✓

---

## Summary

The implementation is **architecturally sound**:

1. ✅ RagTool uses specialized decision/rewrite prompts (correct)
2. ✅ RagTool builds structured context with [RELEVANT] tags (correct)
3. ✅ OllamaLlmService receives RagTool output (correct)
4. ✅ OllamaLlmService applies binding prompts (correct)
5. ✅ Three-tier hierarchy is enforced (correct)

No changes needed to RagTool's prompt usage. The architecture is working as intended.
