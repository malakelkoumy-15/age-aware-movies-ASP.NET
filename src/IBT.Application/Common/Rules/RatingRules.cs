using IBT.Application.Common.Interfaces;
using IBT.Domain.Entities;
using IBT.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Common.Rules;

// The rating rules, the same as history_weights in recommender/core.py.
public static class RatingRules
{
    private const double LikeWeight = 1.0;
    private const double DislikeWeight = -0.5;
    private const double Recency = 0.85;   // for every newer rating

    // The screens and the recommender write "like" and "dislike" in lower case.
    public static string ToText(this RatingAction action) => action == RatingAction.Like ? "like" : "dislike";

    public static bool TryParse(string? text, out RatingAction action)
    {
        action = text == "dislike" ? RatingAction.Dislike : RatingAction.Like;
        return text is "like" or "dislike";
    }

    // How much a rating counts now. newerRatings = how many films were rated after it.
    public static double Weight(RatingAction action, int newerRatings)
        => Math.Round((action == RatingAction.Like ? LikeWeight : DislikeWeight) * Math.Pow(Recency, newerRatings), 3);

    public static IQueryable<Rating> RatingsOf(this IApplicationDbContext context, Guid userId)
        => context.Ratings.AsNoTracking().Where(r => r.UserId == userId);

    // Which films the viewer rated, to show the right thumb on every poster.
    public static Task<Dictionary<Guid, RatingAction>> GetRatedFilmsAsync(
        this IApplicationDbContext context, Guid userId, CancellationToken cancellationToken)
        => context.RatingsOf(userId).ToDictionaryAsync(r => r.MovieId, r => r.Action, cancellationToken);
}
