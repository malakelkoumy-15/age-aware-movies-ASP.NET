using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Movies.DTOs;
using IBT.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Movies.Queries;

// Films to rate, 12 per page.
// Under 13: a varied poster grid in the order of the recommender. The posters shown are remembered.
// 13 and over: the most popular films that the viewer's age allows.
public record GetGridQuery(int Page) : IRequest<GridDto>;

public class GetGridHandler : IRequestHandler<GetGridQuery, GridDto>
{
    private const int PageSize = 12;
    private const int MaxFilms = 240;

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRecommenderService _recommender;
    private readonly IPosterService _posters;

    public GetGridHandler(
        IApplicationDbContext context, ICurrentUserService currentUser, IRecommenderService recommender,
        IPosterService posters)
    {
        _context = context;
        _currentUser = currentUser;
        _recommender = recommender;
        _posters = posters;
    }

    public async Task<GridDto> Handle(GetGridQuery request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var (page, pages, movies) = ViewerRules.UsesGrid(viewer.Age)
            ? await GetChildrensPageAsync(viewer, request.Page, cancellationToken)
            : await GetPopularPageAsync(viewer, request.Page, cancellationToken);

        var films = await _context.BuildFilmsAsync(_posters, viewer.Id, movies, cancellationToken);
        return new GridDto(page, pages, films);
    }

    private async Task<(int, int, List<Movie>)> GetPopularPageAsync(
        User viewer, int requestedPage, CancellationToken cancellationToken)
    {
        var allowed = _context.Movies.AsNoTracking().AllowedFor(viewer.Age);

        var films = Math.Min(MaxFilms, await allowed.CountAsync(cancellationToken));
        var pages = Math.Max(1, (films + PageSize - 1) / PageSize);
        // After the last page the first one comes again.
        var page = ((requestedPage % pages) + pages) % pages;
        var skip = page * PageSize;

        var movies = await allowed.MostPopularFirst()
            .Skip(skip)
            .Take(Math.Min(PageSize, films - skip))
            .ToListAsync(cancellationToken);
        return (page, pages, movies);
    }

    private async Task<(int, int, List<Movie>)> GetChildrensPageAsync(
        User viewer, int requestedPage, CancellationToken cancellationToken)
    {
        var grid = await _recommender.GetGridAsync(
            new GridRequest(viewer.Age, viewer.Gender, requestedPage, PageSize), cancellationToken);

        var movies = await _context.Movies.AsNoTracking()
            .Where(m => grid.MovieIds.Contains(m.MovieLensId))
            .ToListAsync(cancellationToken);
        movies = movies.OrderBy(m => grid.MovieIds.IndexOf(m.MovieLensId)).ToList();   // the recommender's order

        await RememberPostersAsync(viewer.Id, movies, cancellationToken);
        return (grid.Page, grid.Pages, movies);
    }

    private async Task RememberPostersAsync(Guid userId, List<Movie> movies, CancellationToken cancellationToken)
    {
        var ids = movies.Select(m => m.Id).ToList();
        var known = await _context.ShownPosters
            .Where(s => s.UserId == userId && ids.Contains(s.MovieId))
            .Select(s => s.MovieId)
            .ToListAsync(cancellationToken);

        _context.ShownPosters.AddRange(ids.Except(known)
            .Select(id => new ShownPoster { UserId = userId, MovieId = id, ShownAt = DateTime.UtcNow }));
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another tab saved the same posters at the same moment. They are remembered, so nothing is wrong.
        }
    }
}
