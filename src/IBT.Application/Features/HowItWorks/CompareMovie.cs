using System.Text.Json.Serialization;
using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Movies;
using IBT.Application.Features.Movies.DTOs;
using MediatR;

namespace IBT.Application.Features.HowItWorks;

// The recommender run three times: with the current ratings, plus a like, and plus a dislike of one film.
// Nothing is saved.
public record CompareMovieQuery(int MovieLensId) : IRequest<ComparisonDto>;

public record ComparedFilm(int Id, string Title);

public record ComparisonDto(
    MovieDto Film,
    List<ComparedFilm> Current,
    [property: JsonPropertyName("if_like")] List<ComparedFilm> IfLike,
    [property: JsonPropertyName("if_dislike")] List<ComparedFilm> IfDislike);

public class CompareMovieHandler : IRequestHandler<CompareMovieQuery, ComparisonDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRecommenderService _recommender;
    private readonly IPosterService _posters;

    public CompareMovieHandler(
        IApplicationDbContext context, ICurrentUserService currentUser, IRecommenderService recommender,
        IPosterService posters)
    {
        _context = context;
        _currentUser = currentUser;
        _recommender = recommender;
        _posters = posters;
    }

    public async Task<ComparisonDto> Handle(CompareMovieQuery request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var movie = await _context.FindAvailableMovieAsync(viewer, request.MovieLensId, cancellationToken);
        var question = await _context.BuildRecommenderRequestAsync(viewer, new List<string>(), cancellationToken);

        var answer = await _recommender.CompareAsync(new FilmRequest(movie.MovieLensId, question), cancellationToken);

        var ids = answer.Current.Concat(answer.IfLike).Concat(answer.IfDislike).Append(movie.MovieLensId);
        var films = await _context.GetFilmsAsync(_posters, viewer.Id, ids, cancellationToken);
        List<ComparedFilm> Titles(List<int> list) => list.Select(id => new ComparedFilm(id, films[id].Title)).ToList();

        return new ComparisonDto(
            films[movie.MovieLensId], Titles(answer.Current), Titles(answer.IfLike), Titles(answer.IfDislike));
    }
}
