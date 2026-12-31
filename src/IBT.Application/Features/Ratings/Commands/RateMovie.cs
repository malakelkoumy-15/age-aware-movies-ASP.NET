using FluentValidation;
using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Models;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Ratings.DTOs;
using IBT.Domain.Entities;
using IBT.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Ratings.Commands;

public record RateMovieCommand(int MovieLensId, string Action) : IRequest<Result<RatingDto>>;

public class RateMovieValidator : AbstractValidator<RateMovieCommand>
{
    public RateMovieValidator()
        => RuleFor(x => x.Action).Must(a => RatingRules.TryParse(a, out _)).WithMessage("Choose like or dislike.");
}

public class RateMovieHandler : IRequestHandler<RateMovieCommand, Result<RatingDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public RateMovieHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result<RatingDto>> Handle(RateMovieCommand request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var movie = await _context.FindAvailableMovieAsync(viewer, request.MovieLensId, cancellationToken);
        var rating = await FindAsync(viewer.Id, movie.Id, cancellationToken);

        RatingRules.TryParse(request.Action, out var action);
        if (rating is null)
        {
            rating = new Rating { UserId = viewer.Id, MovieId = movie.Id };
            _context.Ratings.Add(rating);
        }

        try
        {
            await SaveAsync(rating, action, cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two quick clicks can both try to add the first rating. The second one then changes the row of the first.
            _context.Ratings.Remove(rating);
            rating = await FindAsync(viewer.Id, movie.Id, cancellationToken);
            if (rating is null) throw;
            await SaveAsync(rating, action, cancellationToken);
        }

        return Result<RatingDto>.Ok(new RatingDto(movie.MovieLensId, action.ToText()));
    }

    private Task<Rating?> FindAsync(Guid userId, Guid movieId, CancellationToken cancellationToken)
        => _context.Ratings.FirstOrDefaultAsync(r => r.UserId == userId && r.MovieId == movieId, cancellationToken);

    private Task<int> SaveAsync(Rating rating, RatingAction action, CancellationToken cancellationToken)
    {
        rating.Action = action;
        rating.RatedAt = DateTime.UtcNow;
        return _context.SaveChangesAsync(cancellationToken);
    }
}
