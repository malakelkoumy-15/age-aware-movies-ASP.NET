namespace IBT.Domain.Entities;

// A poster that a child saw on the poster grid. If it was seen but not rated, the recommender
// takes a little off that film's score. There is at most one row per viewer and film.
public class ShownPoster : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid MovieId { get; set; }
    public Movie Movie { get; set; } = null!;

    public DateTime ShownAt { get; set; }
}
