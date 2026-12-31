using IBT.Domain.Enums;

namespace IBT.Domain.Entities;

// One viewer's opinion of one film. There is at most one row per viewer and film.
public class Rating : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid MovieId { get; set; }
    public Movie Movie { get; set; } = null!;

    public RatingAction Action { get; set; }

    // Decides which ratings are newest. A changed opinion gets a new time.
    public DateTime RatedAt { get; set; }
}
