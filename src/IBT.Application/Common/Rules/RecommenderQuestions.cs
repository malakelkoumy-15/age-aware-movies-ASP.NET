using IBT.Application.Common.Interfaces;
using IBT.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Common.Rules;

public static class RecommenderQuestions
{
    // Everything the recommender needs to know about this viewer
    public static async Task<RecommenderRequest> BuildRecommenderRequestAsync(
        this IApplicationDbContext context, User viewer, List<string> genres, CancellationToken cancellationToken)
    {
        var ratings = await context.RatingsOf(viewer.Id)
            .OrderBy(r => r.RatedAt)
            .Select(r => new { r.Movie.MovieLensId, r.Action })
            .ToListAsync(cancellationToken);

        var shown = await context.ShownPosters.AsNoTracking()
            .Where(s => s.UserId == viewer.Id)
            .Select(s => s.Movie.MovieLensId)
            .ToListAsync(cancellationToken);

        return new RecommenderRequest(
            viewer.Age,
            viewer.Age < 18 ? viewer.Gender : null,
            ratings.Select(r => new HistoryItem(r.MovieLensId, r.Action.ToText())).ToList(),
            shown,
            genres);
    }
}
