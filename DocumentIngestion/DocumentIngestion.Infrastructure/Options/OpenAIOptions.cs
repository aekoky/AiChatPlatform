namespace DocumentIngestion.Infrastructure.Options;

public class OpenAIOptions
{
    public const string SectionName = "OpenAI";

    public string BaseUrl { get; set; } = string.Empty;

    public string EmbeddingModel { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;
}