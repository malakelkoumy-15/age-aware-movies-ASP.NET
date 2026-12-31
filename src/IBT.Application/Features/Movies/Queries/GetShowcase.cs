using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Movies.Queries;

// Poster addresses for the wall behind the login page. Anyone can see that page,
// so it only shows popular films that the youngest group may see.
public record GetShowcaseQuery : IRequest<List<string>>;

public class GetShowcaseHandler : IRequestHandler<GetShowcaseQuery, List<string>>
{
    private const int Films = 24;

    private readonly IApplicationDbContext _context;
    private readonly IPosterService _posters;

    public GetShowcaseHandler(IApplicationDbContext context, IPosterService posters)
    {
        _context = context;
        _posters = posters;
    }

    public async Task<List<string>> Handle(GetShowcaseQuery request, CancellationToken cancellationToken)
    {
        var movies = await _context.Movies.AsNoTracking()
            .AllowedFor(ViewerRules.MinAge)
            .MostPopularFirst()
            .Take(Films)
            .ToListAsync(cancellationToken);
        var posters = await _posters.GetPostersAsync(movies, cancellationToken);
        return movies.Select(m => posters[m.MovieLensId].Poster).OfType<string>().ToList();
    }
}
