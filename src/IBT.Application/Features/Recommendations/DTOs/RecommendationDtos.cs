using IBT.Application.Common.Interfaces;
using IBT.Application.Features.Movies.DTOs;

namespace IBT.Application.Features.Recommendations.DTOs;

// A film plus why it was chosen
public record RecommendedMovieDto : MovieDto
{
    public RecommendedMovieDto(MovieDto movie, RecommendedItem item) : base(movie)
    {
        Reason = item.Reason;
        Shared = item.Shared;
        Match = item.Match;
        Scores = item.Scores;
    }

    public string? Reason { get; init; }      // "Because you liked Toy Story"
    public List<string> Shared { get; init; }
    public int? Match { get; init; }          // percent of the best film's score
    public Scores Scores { get; init; }
}

public record MovieRowDto(string Title, List<MovieDto> Items);

public record RecommendationsDto(
    bool Personal, string? Note, List<RecommendedMovieDto> Items, List<MovieRowDto> Rows, List<TraceStep> Trace);
