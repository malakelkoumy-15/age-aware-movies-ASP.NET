using IBT.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Movies.Queries;

// All genres in the catalogue, in alphabetical order
public record GetGenresQuery : IRequest<List<string>>;

public class GetGenresHandler : IRequestHandler<GetGenresQuery, List<string>>
{
    private readonly IApplicationDbContext _context;

    public GetGenresHandler(IApplicationDbContext context) => _context = context;

    public async Task<List<string>> Handle(GetGenresQuery request, CancellationToken cancellationToken)
    {
        // Each film holds a list of genres, so the lists are combined here and not in SQL.
        var lists = await _context.Movies.AsNoTracking().Select(m => m.Genres).ToListAsync(cancellationToken);
        return lists.SelectMany(g => g).Distinct().Order(StringComparer.Ordinal).ToList();
    }
}
