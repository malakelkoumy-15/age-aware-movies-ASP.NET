using IBT.Domain.Entities;

namespace IBT.Application.Common.Interfaces;

// Finds pictures and a short description for films. Without them the screens show title cards.
public interface IPosterService
{
    // Key: the film's MovieLens number. Every film gets an answer, if need be an empty one.
    Task<IReadOnlyDictionary<int, PosterInfo>> GetPostersAsync(
        IReadOnlyCollection<Movie> movies, CancellationToken cancellationToken);
}

public record PosterInfo(string? Poster, string? Backdrop, string? Overview)
{
    public static readonly PosterInfo None = new(null, null, null);
}
