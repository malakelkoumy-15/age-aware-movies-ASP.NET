using IBT.Application.Features.HowItWorks;

namespace IBT.Application.Common.Interfaces;

// The Python recommender (recommender/service.py). It gets everything it needs with each question and stores nothing.
public interface IRecommenderService
{
    Task<RecommenderResult> RecommendAsync(RecommenderRequest request, CancellationToken cancellationToken);
    Task<GridResult> GetGridAsync(GridRequest request, CancellationToken cancellationToken);
    Task<FilmResult> ExplainAsync(FilmRequest request, CancellationToken cancellationToken);
    Task<List<TasteFeature>> GetTasteAsync(RecommenderRequest request, CancellationToken cancellationToken);
    Task<ComparisonResult> CompareAsync(FilmRequest request, CancellationToken cancellationToken);
    Task<TestCasesDto> RunTestCasesAsync(CancellationToken cancellationToken);
    Task<AboutDto> GetAboutAsync(CancellationToken cancellationToken);
}

// Questions. MovieId is always the MovieLens number.
public record HistoryItem(int MovieId, string Action);

// History: oldest first. Gender: only for viewers under 18.
public record RecommenderRequest(
    int Age, string? Gender, List<HistoryItem> History, List<int> Shown, List<string> Genres);

// One page of the children's poster grid. The first page is number 0.
public record GridRequest(int Age, string? Gender, int Page, int PageSize);

// One film, seen by one viewer
public record FilmRequest(int MovieId, RecommenderRequest Viewer);

// Answers
public record RecommenderResult(
    bool Personal, string? Note, List<RecommendedItem> Items, List<SimilarRow> Rows, List<TraceStep> Trace);

public record GridResult(int Page, int Pages, List<int> MovieIds);

public record FilmResult(WhyThisFilm? Why, List<int> MoreLikeThis);

public record ComparisonResult(List<int> Current, List<int> IfLike, List<int> IfDislike);

public record WhyThisFilm(string? Because, List<string> Shared, double Collaborative, double Content, double Score);

// For example "Animation" with weight 1.2. Below zero = comes from films the viewer did not like.
public record TasteFeature(string Feature, double Weight);

public record RecommendedItem(int MovieId, string? Reason, List<string> Shared, int? Match, Scores Scores);

public record Scores(double Collaborative, double Content, double Final);

public record SimilarRow(string Title, List<int> MovieIds);

public record TraceStep(string Step, string Value);
