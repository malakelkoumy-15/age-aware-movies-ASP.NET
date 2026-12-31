using IBT.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using IBT.Application.Common.Interfaces;

namespace IBT.Data;

public class AppDbContext : DbContext, IApplicationDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Rating> Ratings => Set<Rating>();
    public DbSet<ShownPoster> ShownPosters => Set<ShownPoster>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>().HasQueryFilter(u => !u.IsDeleted);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Email).HasMaxLength(256).IsRequired();
            entity.Property(u => u.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(u => u.LastName).HasMaxLength(100).IsRequired();
            entity.Property(u => u.Gender).HasMaxLength(1);
            entity.Ignore(u => u.FullName);
            entity.Property(u => u.Roles).HasConversion<int>();
        });

        modelBuilder.Entity<Movie>(entity =>
        {
            entity.HasQueryFilter(m => !m.IsDeleted);
            entity.HasIndex(m => m.MovieLensId).IsUnique();
            entity.HasIndex(m => m.Popularity);
            entity.Property(m => m.Title).HasMaxLength(200).IsRequired();
            entity.Property(m => m.Year).HasMaxLength(4);
            entity.Property(m => m.AgeLabel).HasMaxLength(20);
        });

        modelBuilder.Entity<Rating>(entity =>
        {
            entity.HasQueryFilter(r => !r.IsDeleted);
            entity.HasIndex(r => new { r.UserId, r.MovieId }).IsUnique();   // one rating per viewer and film
            // When an account or a film is removed, its ratings go with it.
            entity.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(r => r.Movie).WithMany().HasForeignKey(r => r.MovieId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShownPoster>(entity =>
        {
            entity.HasQueryFilter(s => !s.IsDeleted);
            entity.HasIndex(s => new { s.UserId, s.MovieId }).IsUnique();   // each poster is remembered once
            entity.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(s => s.Movie).WithMany().HasForeignKey(s => s.MovieId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<User>().HasData(new User
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Email = "admin@ibt.edu",
            FirstName = "System",
            LastName = "Administrator",
            Age = 30,
            IsActive = true,
            Roles = IBT.Domain.Enums.UserRole.SysAdmin | IBT.Domain.Enums.UserRole.User,
            CreatedAt = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Modified)
                entry.Entity.UpdatedAt = DateTime.UtcNow;
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}
