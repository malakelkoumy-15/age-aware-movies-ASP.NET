using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Models;
using IBT.Application.Common.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Ratings.Commands;

public record RemoveRatingCommand(int MovieLensId) : IRequest<Result>;

public class RemoveRatingHandler : IRequestHandler<RemoveRatingCommand, Result>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public RemoveRatingHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(RemoveRatingCommand request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);

        // Really removed, not only marked as deleted. No error if the film was not rated.
        var ratings = await _context.Ratings
            .Where(r => r.UserId == viewer.Id && r.Movie.MovieLensId == request.MovieLensId)
            .ToListAsync(cancellationToken);
        _context.Ratings.RemoveRange(ratings);
        await _context.SaveChangesAsync(cancellationToken);
        return Result.Ok("Rating removed.");
    }
}
