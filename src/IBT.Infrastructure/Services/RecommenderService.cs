using System.Net.Http.Json;
using IBT.Application.Common.Exceptions;
using IBT.Application.Common.Interfaces;
using IBT.Application.Features.HowItWorks;
using Microsoft.Extensions.Logging;

namespace IBT.Infrastructure.Services;

// Talks to the Python program in the recommender folder. The address is Recommender:Url in appsettings.json.
public class RecommenderService : IRecommenderService
{
    private readonly HttpClient _http;
    private readonly ILogger<RecommenderService> _logger;

    public RecommenderService(HttpClient http, ILogger<RecommenderService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public Task<RecommenderResult> RecommendAsync(RecommenderRequest request, CancellationToken cancellationToken)
        => AskAsync<RecommenderResult>("recommend", request, cancellationToken);

    public Task<GridResult> GetGridAsync(GridRequest request, CancellationToken cancellationToken)
        => AskAsync<GridResult>("grid", request, cancellationToken);

    public Task<FilmResult> ExplainAsync(FilmRequest request, CancellationToken cancellationToken)
        => AskAsync<FilmResult>("film", request, cancellationToken);

    public Task<List<TasteFeature>> GetTasteAsync(RecommenderRequest request, CancellationToken cancellationToken)
        => AskAsync<List<TasteFeature>>("taste", request, cancellationToken);

    public Task<ComparisonResult> CompareAsync(FilmRequest request, CancellationToken cancellationToken)
        => AskAsync<ComparisonResult>("compare", request, cancellationToken);

    public Task<TestCasesDto> RunTestCasesAsync(CancellationToken cancellationToken)
        => AskAsync<TestCasesDto>("tests", null, cancellationToken);

    public Task<AboutDto> GetAboutAsync(CancellationToken cancellationToken)
        => AskAsync<AboutDto>("about", null, cancellationToken);

    private async Task<T> AskAsync<T>(string path, object? question, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = question is null
                ? await _http.GetAsync(path, cancellationToken)
                : await _http.PostAsJsonAsync(path, question, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new ServiceUnavailableException("The recommender is not running. Start it, then try again.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("The recommender answered {Status} on {Path}", (int)response.StatusCode, path);
                throw new ServiceUnavailableException("The recommender had a problem. Its window shows what went wrong.");
            }

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
                ?? throw new ServiceUnavailableException("The recommender gave an empty answer.");
        }
    }
}
