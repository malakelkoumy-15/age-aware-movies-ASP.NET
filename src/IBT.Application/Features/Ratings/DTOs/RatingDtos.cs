using System.Text.Json.Serialization;

namespace IBT.Application.Features.Ratings.DTOs;

// What the screen sends: "like" or "dislike"
public record RateRequest(string Action);

// The rating of one film after a change
public record RatingDto(int Id, [property: JsonPropertyName("my_rating")] string MyRating);
