using System.Text.Json.Serialization;
using IBT.Application.Common.Interfaces;
using MediatR;

namespace IBT.Application.Features.HowItWorks;

// The settings of the recommender, read from core.py, so the page always shows the numbers that are really used.
public record GetAboutQuery : IRequest<AboutDto>;

public record AboutDto(
    double Alpha,
    double Beta,
    int Neighbours,
    [property: JsonPropertyName("pop_penalty")] double PopPenalty,
    [property: JsonPropertyName("w_cf")] double WeightCollaborative,
    [property: JsonPropertyName("w_content")] double WeightContent,
    double Recency,
    double Like,
    double Dislike,
    [property: JsonPropertyName("seen_penalty")] double SeenPenalty,
    [property: JsonPropertyName("young_age")] int YoungAge,
    [property: JsonPropertyName("young_penalty")] double YoungPenalty,
    Dictionary<string, string> Tiers,
    int Films);

public class GetAboutHandler : IRequestHandler<GetAboutQuery, AboutDto>
{
    private readonly IRecommenderService _recommender;

    public GetAboutHandler(IRecommenderService recommender) => _recommender = recommender;

    public Task<AboutDto> Handle(GetAboutQuery request, CancellationToken cancellationToken)
        => _recommender.GetAboutAsync(cancellationToken);
}
