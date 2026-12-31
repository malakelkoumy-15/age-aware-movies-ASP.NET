using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Movies.DTOs;
using IBT.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Movies;

public static class FilmLookup
{
    // Films for the screen: each with the viewer's own rating and its poster, in the same order.
    public static async Task<List<MovieDto>> BuildFilmsAsync(
        this IApplicationDbContext context, IPosterService posterService, Guid viewerId, List<Movie> movies,
        CancellationToken cancellationToken)
    {
        var rated = await context.GetRatedFilmsAsync(viewerId, cancellationToken);
        var posters = await posterService.GetPostersAsync(movies, cancellationToken);
        return movies
            .Select(m => MovieDto.From(m, rated.TryGetValue(m.Id, out var action) ? action : null, posters[m.MovieLensId]))
            .ToList();
    }

    // The recommender answers with film numbers only. This finds the films that belong to them.
    public static async Task<Dictionary<int, MovieDto>> GetFilmsAsync(
        this IApplicationDbContext context, IPosterService posterService, Guid viewerId, IEnumerable<int> movieLensIds,
        CancellationToken cancellationToken)
    {
        var ids = movieLensIds.Distinct().ToList();
        var movies = await context.Movies.AsNoTracking()
            .Where(m => ids.Contains(m.MovieLensId))
            .ToListAsync(cancellationToken);
        var films = await context.BuildFilmsAsync(posterService, viewerId, movies, cancellationToken);
        return films.ToDictionary(m => m.Id);
    }
}
