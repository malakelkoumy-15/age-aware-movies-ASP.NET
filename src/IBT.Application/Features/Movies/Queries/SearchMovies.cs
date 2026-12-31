using FluentValidation;
using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Movies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Movies.Queries;

// Films whose title contains the text, only those allowed for the viewer's age or already rated
public record SearchMoviesQuery(string Text) : IRequest<List<MovieDto>>;

public class SearchMoviesValidator : AbstractValidator<SearchMoviesQuery>
{
    public SearchMoviesValidator()
        => RuleFor(x => x.Text).NotEmpty().MaximumLength(60).WithName("Search text");
}

public class SearchMoviesHandler : IRequestHandler<SearchMoviesQuery, List<MovieDto>>
{
    private const int MaxResults = 24;

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IPosterService _posters;

    public SearchMoviesHandler(
        IApplicationDbContext context, ICurrentUserService currentUser, IPosterService posters)
    {
        _context = context;
        _currentUser = currentUser;
        _posters = posters;
    }

    public async Task<List<MovieDto>> Handle(SearchMoviesQuery request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var text = request.Text.Trim().ToLowerInvariant();

        var movies = await _context.Movies.AsNoTracking()
            .Where(m => m.SearchText.Contains(text))
            // Allowed for the age, or already rated by this viewer (before the age was lowered)
            .Where(m => m.MinimumAge <= viewer.Age
                        || _context.Ratings.Any(r => r.UserId == viewer.Id && r.MovieId == m.Id))
            .MostPopularFirst()
            .Take(MaxResults)
            .ToListAsync(cancellationToken);

        return await _context.BuildFilmsAsync(_posters, viewer.Id, movies, cancellationToken);
    }
}
