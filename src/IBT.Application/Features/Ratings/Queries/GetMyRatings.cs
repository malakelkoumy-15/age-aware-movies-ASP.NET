using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Movies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Ratings.Queries;

// The viewer's rated films, newest first, with how much each one counts now
public record GetMyRatingsQuery : IRequest<List<MovieDto>>;

public class GetMyRatingsHandler : IRequestHandler<GetMyRatingsQuery, List<MovieDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IPosterService _posters;

    public GetMyRatingsHandler(
        IApplicationDbContext context, ICurrentUserService currentUser, IPosterService posters)
    {
        _context = context;
        _currentUser = currentUser;
        _posters = posters;
    }

    public async Task<List<MovieDto>> Handle(GetMyRatingsQuery request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var ratings = await _context.RatingsOf(viewer.Id)
            .Include(r => r.Movie)
            .OrderByDescending(r => r.RatedAt)
            .ToListAsync(cancellationToken);

        var art = await _posters.GetPostersAsync(ratings.Select(r => r.Movie).ToList(), cancellationToken);

        // The position in the list is also the number of newer ratings.
        return ratings
            .Select((r, position) => MovieDto.From(r.Movie, r.Action, art[r.Movie.MovieLensId]) with
            {
                Weight = RatingRules.Weight(r.Action, position)
            })
            .ToList();
    }
}
