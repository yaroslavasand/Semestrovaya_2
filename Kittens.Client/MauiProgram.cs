using Microsoft.Extensions.DependencyInjection;

namespace Kittens.Client;
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        
        builder.Services.AddSingleton<NetworkClient>();

        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<LobbyPage>();
        builder.Services.AddTransient<GamePage>();

        return builder.Build();
    }
}
