using IBT.Application.Common.Interfaces;
using IBT.Data;
using IBT.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IBT.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(
                configuration.GetConnectionString("DefaultConnection")
                    ?? "Data Source=ibt.db"));

        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<AppDbContext>());

        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        // The Python recommender. 180 seconds, because its 17 test cases can take a minute.
        services.AddHttpClient<IRecommenderService, RecommenderService>(client =>
        {
            client.BaseAddress = new Uri(configuration["Recommender:Url"] ?? "http://127.0.0.1:8001/");
            client.Timeout = TimeSpan.FromSeconds(180);
        });

        // Posters from TMDb. The address can contain the key, so these requests are never written to the log.
        services.AddHttpClient(PosterService.ClientName, client =>
        {
            client.BaseAddress = new Uri(configuration["Tmdb:Url"] ?? "https://api.themoviedb.org/3/");
            client.Timeout = TimeSpan.FromSeconds(6);
        }).RemoveAllLoggers();
        services.AddSingleton<IPosterService, PosterService>();

        return services;
    }
}
