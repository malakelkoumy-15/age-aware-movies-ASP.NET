using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Movies;
using IBT.Application.Features.Recommendations.DTOs;
using MediatR;

namespace IBT.Application.Features.Recommendations.Queries;

// Ten films for the logged-in viewer. Genres: names with a comma between them, or empty for all.
public record GetRecommendationsQuery(string? Genres) : IRequest<RecommendationsDto>;

public class GetRecommendationsHandler : IRequestHandler<GetRecommendationsQuery, RecommendationsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRecommenderService _recommender;
    private readonly IPosterService _posters;

    public GetRecommendationsHandler(
        IApplicationDbContext context, ICurrentUserService currentUser, IRecommenderService recommender,
        IPosterService posters)
    {
        _context = context;
        _currentUser = currentUser;
        _recommender = recommender;
        _posters = posters;
    }

    public async Task<RecommendationsDto> Handle(GetRecommendationsQuery request, CancellationToken cancellationToken)
    {
        // 1. Read the viewer and the ratings from the database
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var genres = (request.Genres ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        var question = await _context.BuildRecommenderRequestAsync(viewer, genres, cancellationToken);

        // 2. Let Python choose the films
        var answer = await _recommender.RecommendAsync(question, cancellationToken);

        // 3. Python answers with numbers only, so add title, genres, poster and the viewer's own rating
        var ids = answer.Items.Select(i => i.MovieId).Concat(answer.Rows.SelectMany(r => r.MovieIds));
        var films = await _context.GetFilmsAsync(_posters, viewer.Id, ids, cancellationToken);

        return new RecommendationsDto(
            answer.Personal,
            answer.Note,
            answer.Items.Select(i => new RecommendedMovieDto(films[i.MovieId], i)).ToList(),
            answer.Rows.Select(r => new MovieRowDto(r.Title, r.MovieIds.Select(id => films[id]).ToList())).ToList(),
            answer.Trace);
    }
}
