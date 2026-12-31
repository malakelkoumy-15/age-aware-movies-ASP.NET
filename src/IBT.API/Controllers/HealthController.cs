using IBT.Application.Features.Health.DTOs;
using IBT.Application.Features.Health.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IBT.API.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly ISender _sender;

    public HealthController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<HealthDto>> GetHealth(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetHealthQuery(), cancellationToken));
}
