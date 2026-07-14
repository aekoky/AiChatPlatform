namespace AiService.Infrastructure.Options;

public class OpenAIOptions
{
    public const string SectionName = "OpenAI";

    public string BaseUrl { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string InstructModel { get; set; } = string.Empty;

    public string EmbeddingModel { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;
}