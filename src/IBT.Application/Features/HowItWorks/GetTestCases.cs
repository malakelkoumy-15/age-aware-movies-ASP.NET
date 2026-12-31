using System.Text.Json.Serialization;
using IBT.Application.Common.Interfaces;
using MediatR;

namespace IBT.Application.Features.HowItWorks;

// The 17 test cases of the thesis (run_tests in recommender/core.py).
// The first time takes up to a minute. The recommender keeps the result until it is restarted.
public record GetTestCasesQuery : IRequest<TestCasesDto>;

public record TestCasesDto(int Passed, int Total, List<TestCaseDto> Cases);

// The names in quotes are the column names in core.py.
public record TestCaseDto(
    [property: JsonPropertyName("ID")] string Id,
    [property: JsonPropertyName("Test case")] string Name,
    [property: JsonPropertyName("Input")] string Input,
    [property: JsonPropertyName("Expected")] string Expected,
    [property: JsonPropertyName("Actual")] string Actual,
    [property: JsonPropertyName("Result")] string Result);

public class GetTestCasesHandler : IRequestHandler<GetTestCasesQuery, TestCasesDto>
{
    private readonly IRecommenderService _recommender;

    public GetTestCasesHandler(IRecommenderService recommender) => _recommender = recommender;

    public Task<TestCasesDto> Handle(GetTestCasesQuery request, CancellationToken cancellationToken)
        => _recommender.RunTestCasesAsync(cancellationToken);
}
