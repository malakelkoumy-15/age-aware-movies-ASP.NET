using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Movies.DTOs;
using MediatR;

namespace IBT.Application.Features.Movies.Queries;

// One film: why it fits this viewer, and 12 similar films
public record GetMovieDetailQuery(int MovieLensId) : IRequest<MovieDetailDto>;

public class GetMovieDetailHandler : IRequestHandler<GetMovieDetailQuery, MovieDetailDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRecommenderService _recommender;
    private readonly IPosterService _posters;

    public GetMovieDetailHandler(
        IApplicationDbContext context, ICurrentUserService currentUser, IRecommenderService recommender,
        IPosterService posters)
    {
        _context = context;
        _currentUser = currentUser;
        _recommender = recommender;
        _posters = posters;
    }

    public async Task<MovieDetailDto> Handle(GetMovieDetailQuery request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var movie = await _context.FindAvailableMovieAsync(viewer, request.MovieLensId, cancellationToken);
        var question = await _context.BuildRecommenderRequestAsync(viewer, new List<string>(), cancellationToken);

        var answer = await _recommender.ExplainAsync(new FilmRequest(movie.MovieLensId, question), cancellationToken);

        var films = await _context.GetFilmsAsync(
            _posters, viewer.Id, answer.MoreLikeThis.Append(movie.MovieLensId), cancellationToken);
        return new MovieDetailDto(
            films[movie.MovieLensId], answer.Why, answer.MoreLikeThis.Select(id => films[id]).ToList());
    }
}
