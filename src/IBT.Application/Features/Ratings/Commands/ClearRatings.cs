using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Models;
using IBT.Application.Common.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Ratings.Commands;

// Removes every rating of the logged-in viewer and forgets the posters seen, so everything starts again
public record ClearRatingsCommand : IRequest<Result>;

public class ClearRatingsHandler : IRequestHandler<ClearRatingsCommand, Result>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public ClearRatingsHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(ClearRatingsCommand request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var ratings = await _context.Ratings.Where(r => r.UserId == viewer.Id).ToListAsync(cancellationToken);
        var shown = await _context.ShownPosters.Where(s => s.UserId == viewer.Id).ToListAsync(cancellationToken);
        _context.Ratings.RemoveRange(ratings);
        _context.ShownPosters.RemoveRange(shown);
        await _context.SaveChangesAsync(cancellationToken);
        return Result.Ok("All ratings removed.");
    }
}
