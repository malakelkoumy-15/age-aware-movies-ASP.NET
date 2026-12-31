using IBT.Application.Common.Interfaces;
using IBT.Application.Features.Health.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Health.Queries;

public record GetHealthQuery : IRequest<HealthDto>;

public class GetHealthHandler : IRequestHandler<GetHealthQuery, HealthDto>
{
    private readonly IApplicationDbContext _context;

    public GetHealthHandler(IApplicationDbContext context) => _context = context;

    public async Task<HealthDto> Handle(GetHealthQuery request, CancellationToken cancellationToken)
        => new(true, await _context.Movies.CountAsync(cancellationToken), "sqlite");
}
