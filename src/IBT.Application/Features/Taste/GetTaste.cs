using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Rules;
using MediatR;

namespace IBT.Application.Features.Taste;

// What the recommender learned: at most 8 features that pull films up and 8 that push films down
public record GetTasteQuery : IRequest<List<TasteFeature>>;

public class GetTasteHandler : IRequestHandler<GetTasteQuery, List<TasteFeature>>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRecommenderService _recommender;

    public GetTasteHandler(
        IApplicationDbContext context, ICurrentUserService currentUser, IRecommenderService recommender)
    {
        _context = context;
        _currentUser = currentUser;
        _recommender = recommender;
    }

    public async Task<List<TasteFeature>> Handle(GetTasteQuery request, CancellationToken cancellationToken)
    {
        var viewer = await _context.GetViewerAsync(_currentUser, cancellationToken);
        var question = await _context.BuildRecommenderRequestAsync(viewer, new List<string>(), cancellationToken);
        return await _recommender.GetTasteAsync(question, cancellationToken);
    }
}
