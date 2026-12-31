using IBT.Application.Common.Exceptions;
using IBT.Application.Common.Interfaces;
using IBT.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Common.Rules;

public static class ViewerLookup
{
    // The logged-in viewer, read fresh from the database, so a changed age counts at once.
    public static async Task<User> GetViewerAsync(
        this IApplicationDbContext context, ICurrentUserService currentUser, CancellationToken cancellationToken)
        => await context.Users.AsNoTracking()
               .FirstOrDefaultAsync(u => u.Id == currentUser.UserId && u.IsActive, cancellationToken)
           ?? throw new NotFoundException("Account", currentUser.UserId);
}
