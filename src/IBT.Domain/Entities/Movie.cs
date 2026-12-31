namespace IBT.Domain.Entities;

public class Movie : BaseEntity
{
    // The number from the MovieLens data. Web addresses and the recommender use this one, not the Guid.
    public int MovieLensId { get; set; }

    public string Title { get; set; } = string.Empty;           // "The Matrix"
    public string OriginalTitle { get; set; } = string.Empty;   // "Matrix, The (1999)"
    public string SearchText { get; set; } = string.Empty;      // both titles in lower case
    public string Year { get; set; } = string.Empty;
    public List<string> Genres { get; set; } = new();

    // How many MovieLens users liked it (rating above 3)
    public int Popularity { get; set; }

    public string AgeLabel { get; set; } = string.Empty;        // "PG-13", "Not rated", ...

    // Lowest age that may see the film: 0, 7, 13 or 18. Calculated by the age rule in recommender/core.py.
    public int MinimumAge { get; set; }

    public int? TmdbId { get; set; }
    public string? ImdbId { get; set; }
}
