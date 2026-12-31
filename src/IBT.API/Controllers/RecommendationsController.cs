using IBT.Application.Common.Interfaces;
using IBT.Application.Features.Recommendations.DTOs;
using IBT.Application.Features.Recommendations.Queries;
using IBT.Application.Features.Taste;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IBT.API.Controllers;

[ApiController]
[Route("api/recommendations")]
[Authorize]
public class RecommendationsController : ControllerBase
{
    private readonly ISender _sender;

    public RecommendationsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<RecommendationsDto>> Get(
        [FromQuery] string? genres, CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetRecommendationsQuery(genres), cancellationToken));

    [HttpGet("/api/taste")]
    public async Task<ActionResult<List<TasteFeature>>> GetTaste(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetTasteQuery(), cancellationToken));
}
