using Library.Modules.AI.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Library.Modules.AI;

public static class AiModuleExtensions
{
    /// <summary>
    /// Đăng ký các dịch vụ AI Chatbot (Gemini API client + MediatR tool caller) vào DI container.
    /// </summary>
    public static IServiceCollection AddLibraryAiModule(this IServiceCollection services)
    {
        services.AddScoped<LibraryAssistantTools>();
        services.AddHttpClient<IGeminiChatService, GeminiChatService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(25);
        });

        return services;
    }
}

