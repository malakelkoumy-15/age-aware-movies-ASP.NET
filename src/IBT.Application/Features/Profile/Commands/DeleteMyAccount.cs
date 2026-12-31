using IBT.Application.Common.Exceptions;
using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Profile.Commands;

public record DeleteMyAccountCommand : IRequest<Result>;

public class DeleteMyAccountHandler : IRequestHandler<DeleteMyAccountCommand, Result>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public DeleteMyAccountHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteMyAccountCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == _currentUser.UserId && u.IsActive, cancellationToken)
            ?? throw new NotFoundException("Account", _currentUser.UserId);

        // The app promises "for good", so the row is really removed and not only marked as deleted.
        // The database removes the ratings and seen posters with it (see AppDbContext).
        _context.Users.Remove(user);
        await _context.SaveChangesAsync(cancellationToken);
        return Result.Ok("Your account and all its data were deleted.");
    }
}
