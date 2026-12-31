using IBT.Application.Common.Exceptions;
using IBT.Application.Common.Interfaces;
using IBT.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Common.Rules;

// The film rules that several queries share.
public static class MovieRules
{
    // The age rule. MinimumAge was calculated by recommender/core.py when the films were exported.
    public static IQueryable<Movie> AllowedFor(this IQueryable<Movie> movies, int age)
        => movies.Where(m => m.MinimumAge <= age);

    // Most popular first. Films with the same popularity follow their MovieLens number, as in the old app.
    public static IQueryable<Movie> MostPopularFirst(this IQueryable<Movie> movies)
        => movies.OrderByDescending(m => m.Popularity).ThenBy(m => m.MovieLensId);

    // A film the viewer may open or rate: allowed for the age, or already rated before the age was lowered.
    public static async Task<Movie> FindAvailableMovieAsync(
        this IApplicationDbContext context, User viewer, int movieLensId, CancellationToken cancellationToken)
    {
        var movie = await context.Movies.AsNoTracking()
            .FirstOrDefaultAsync(m => m.MovieLensId == movieLensId, cancellationToken);

        if (movie is null || (movie.MinimumAge > viewer.Age
                && !await context.RatingsOf(viewer.Id).AnyAsync(r => r.MovieId == movie.Id, cancellationToken)))
            throw new NotFoundException("This film is not available for this account.");
        return movie;
    }
}
