using AiService.Application.Handlers;
using AiService.Application.Services;
using AiService.Infrastructure.Options;
using AiService.Infrastructure.Persistence;
using AiService.Infrastructure.Services;
using BuildingBlocks.Contracts.LlmEvents;
using BuildingBlocks.Contracts.SessionEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OllamaSharp;
using OpenAI;
using System.ClientModel;
using Wolverine;
using Wolverine.RabbitMQ;

namespace AiService.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddOllamaLlmClient(this IServiceCollection services)
    {
        services.AddKeyedChatClient("BaseChatClient", sp =>
        {
            var options = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
            return new OllamaApiClient(options.BaseUrl, options.Model);
        });

        services.AddKeyedChatClient("InstructChatClient", sp =>
        {
            var options = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
            return new OllamaApiClient(options.BaseUrl, options.InstructModel);
        });

        services.AddEmbeddingGenerator(sp =>
        {
            var options = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
            return new OllamaApiClient(options.BaseUrl, options.EmbeddingModel);
        });

        return services;
    }

    public static IServiceCollection AddOpenAILlmClient(this IServiceCollection services)
    {
        services.AddKeyedChatClient("BaseChatClient", sp =>
        {
            var options = sp.GetRequiredService<IOptions<OpenAIOptions>>().Value;
            var apiKey = new ApiKeyCredential(options.ApiKey);
            var clientOptions = new OpenAIClientOptions
            {
                Endpoint = new Uri(options.BaseUrl)
            };
            return new OpenAIClient(apiKey, clientOptions).GetChatClient(options.Model).AsIChatClient();
        });

        services.AddKeyedChatClient("InstructChatClient", sp =>
        {
            var options = sp.GetRequiredService<IOptions<OpenAIOptions>>().Value;
            var apiKey = new ApiKeyCredential(options.ApiKey);
            var clientOptions = new OpenAIClientOptions
            {
                Endpoint = new Uri(options.BaseUrl)
            };
            return new OpenAIClient(apiKey, clientOptions).GetChatClient(options.InstructModel).AsIChatClient();

        });
        services.AddEmbeddingGenerator(sp =>
        {
            var options = sp.GetRequiredService<IOptions<OpenAIOptions>>().Value;
            var apiKey = new ApiKeyCredential(options.ApiKey);
            var clientOptions = new OpenAIClientOptions
            {
                Endpoint = new Uri(options.BaseUrl)
            };
            return new OpenAIClient(apiKey, clientOptions).GetEmbeddingClient(options.EmbeddingModel).AsIEmbeddingGenerator();
        });

        return services;
    }

    public static IServiceCollection AddRagRetrieval(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AiPromptOptions>(configuration.GetSection(AiPromptOptions.SectionName));

        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Postgres connection string is missing.");

        services.AddDbContext<AiDbContext>(opts =>
            opts.UseNpgsql(connectionString, o => o.UseVector()));

        services.AddSingleton<LlmCancellationRegistry>();

        services.AddScoped<IRagRetrievalService, PgVectorRetrievalService>();
        services.AddScoped<IRagTool, RagTool>();
        services.AddScoped<ILlmService, OllamaLlmService>();

        return services;
    }


    public static void ConfigureWolverine(this WolverineOptions opts, IServiceCollection services)
    {
        var serviceProvider = services.BuildServiceProvider();
        var rabbitOptions = serviceProvider.GetRequiredService<IOptions<RabbitMqOptions>>().Value;

        opts.Discovery.IncludeAssembly(typeof(GenerateAiResponseHandler).Assembly);
        // Set a longer timeout for LLM operations, as they can take time to complete
        opts.DefaultExecutionTimeout = TimeSpan.FromSeconds(3000);
        opts.CodeGeneration.AlwaysUseServiceLocationFor<DbContextOptions<AiDbContext>>();

        opts.UseRuntimeCompilation();

        opts.UseRabbitMq(new Uri(rabbitOptions.Uri));

        opts.ListenToRabbitQueue("llm-requests")
            .UseDurableInbox()
            .Sequential();

        opts.ListenToRabbitQueue("llm-summarization")
            .UseDurableInbox()
            .Sequential();

        opts.PublishMessage<LlmTokensGeneratedEvent>()
            .ToRabbitQueue("llm-tokens")
            .SendInline(); // Stream immediately, do not wait for the outbox to clear

        opts.PublishMessage<LlmSourcesFoundEvent>()
            .ToRabbitQueue("llm-sources");

        opts.PublishMessage<LlmResponseRetryingEvent>()
            .ToRabbitQueue("llm-retrying")
            .SendInline();

        opts.PublishMessage<SessionSummaryGeneratedEvent>()
            .ToRabbitQueue("summary-tokens")
            .UseDurableOutbox();

        opts.PublishMessage<LlmResponseCompletedEvent>()
            .ToRabbitExchange("llm-completed")
            .UseDurableOutbox();

        opts.PublishMessage<LlmResponseGaveUpEvent>()
            .ToRabbitExchange("llm-gave-up")
            .UseDurableOutbox();
    }
}
