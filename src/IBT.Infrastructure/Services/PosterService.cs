using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using IBT.Application.Common.Interfaces;
using IBT.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IBT.Infrastructure.Services;

// Pictures and descriptions from TMDb (themoviedb.org). The key is Tmdb:ApiKey in the user secrets.
// There is one PosterService for the whole program, so each film is looked up only once.
public class PosterService : IPosterService
{
    public const string ClientName = "tmdb";
    private const string Images = "https://image.tmdb.org/t/p/";
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromMinutes(1);

    private readonly IHttpClientFactory _clients;
    private readonly ILogger<PosterService> _logger;
    private readonly string? _key;
    private readonly ConcurrentDictionary<int, PosterInfo> _known = new();
    private readonly SemaphoreSlim _eightAtATime = new(8);
    private DateTime _pausedUntil = DateTime.MinValue;

    public PosterService(IHttpClientFactory clients, IConfiguration configuration, ILogger<PosterService> logger)
    {
        _clients = clients;
        _logger = logger;
        _key = configuration["Tmdb:ApiKey"]?.Trim();
    }

    public async Task<IReadOnlyDictionary<int, PosterInfo>> GetPostersAsync(
        IReadOnlyCollection<Movie> movies, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(_key))
            await Task.WhenAll(movies
                .Where(m => !_known.ContainsKey(m.MovieLensId))
                .Select(m => LookUpAsync(m, cancellationToken)));

        return movies.ToDictionary(m => m.MovieLensId, m => _known.GetValueOrDefault(m.MovieLensId, PosterInfo.None));
    }

    private async Task LookUpAsync(Movie movie, CancellationToken cancellationToken)
    {
        await _eightAtATime.WaitAsync(cancellationToken);
        try
        {
            if (DateTime.UtcNow < _pausedUntil) return;

            // First by TMDb number. Without a poster there, by IMDb number.
            var film = movie.TmdbId is > 0
                ? await AskAsync<TmdbFilm>($"movie/{movie.TmdbId}", cancellationToken)
                : null;
            if (string.IsNullOrEmpty(film?.Poster) && movie.ImdbId?.StartsWith("tt") == true)
                film = (await AskAsync<TmdbSearch>($"find/{movie.ImdbId}?external_source=imdb_id", cancellationToken))
                    ?.Films?.FirstOrDefault();

            _known[movie.MovieLensId] = new PosterInfo(
                string.IsNullOrEmpty(film?.Poster) ? null : $"{Images}w342{film.Poster}",
                string.IsNullOrEmpty(film?.Backdrop) ? null : $"{Images}w1280{film.Backdrop}",
                string.IsNullOrEmpty(film?.Overview) ? null : film.Overview);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException
                                   || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // Posters are only decoration: show title cards now and try again in a minute.
            _pausedUntil = DateTime.UtcNow + PauseAfterFailure;
            _logger.LogWarning("TMDb does not answer ({Reason}). Title cards are shown; next try in a minute.",
                (ex as HttpRequestException)?.StatusCode?.ToString() ?? ex.GetType().Name);
        }
        finally
        {
            _eightAtATime.Release();
        }
    }

    private async Task<T?> AskAsync<T>(string address, CancellationToken cancellationToken) where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        if (_key!.Length > 40)   // the long "read access token"
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key);
        else                     // the short API key
            request.RequestUri = new Uri(
                address + (address.Contains('?') ? "&" : "?") + "api_key=" + Uri.EscapeDataString(_key), UriKind.Relative);

        using var response = await _clients.CreateClient(ClientName).SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;   // TMDb does not know this film
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    private record TmdbFilm(
        [property: JsonPropertyName("poster_path")] string? Poster,
        [property: JsonPropertyName("backdrop_path")] string? Backdrop,
        [property: JsonPropertyName("overview")] string? Overview);

    private record TmdbSearch([property: JsonPropertyName("movie_results")] List<TmdbFilm>? Films);
}
