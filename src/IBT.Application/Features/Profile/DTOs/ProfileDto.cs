using System.Text.Json.Serialization;
using IBT.Application.Common.Rules;
using IBT.Domain.Entities;
using IBT.Domain.Enums;

namespace IBT.Application.Features.Profile.DTOs;

// The names in quotes are the ones the old app used, so the copied screens keep working.
public record ProfileDto(
    string Username,
    int Age,
    string? Gender,
    string Tier,
    [property: JsonPropertyName("tier_text")] string TierText,
    [property: JsonPropertyName("uses_grid")] bool UsesGrid,
    [property: JsonPropertyName("n_likes")] int Likes,
    [property: JsonPropertyName("n_dislikes")] int Dislikes)
{
    public static ProfileDto From(User user, IReadOnlyDictionary<Guid, RatingAction> rated) => new(
        user.FirstName, user.Age, user.Gender,
        ViewerRules.Tier(user.Age), ViewerRules.TierText(user.Age), ViewerRules.UsesGrid(user.Age),
        rated.Values.Count(a => a == RatingAction.Like), rated.Values.Count(a => a == RatingAction.Dislike));
}
