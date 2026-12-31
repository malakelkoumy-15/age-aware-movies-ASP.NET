using System.Text.Json.Serialization;
using IBT.Application.Common.Interfaces;

namespace IBT.Application.Features.Movies.DTOs;

// One film for the film window
public record MovieDetailDto : MovieDto
{
    public MovieDetailDto(MovieDto movie, WhyThisFilm? why, List<MovieDto> moreLikeThis) : base(movie)
    {
        Why = why;
        MoreLikeThis = moreLikeThis;
    }

    public WhyThisFilm? Why { get; init; }   // empty without a like, or when the film is already rated
    [JsonPropertyName("more_like_this")] public List<MovieDto> MoreLikeThis { get; init; }
}
