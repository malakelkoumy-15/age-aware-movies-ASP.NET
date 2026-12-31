using IBT.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<Movie> Movies { get; }
    DbSet<Rating> Ratings { get; }
    DbSet<ShownPoster> ShownPosters { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
