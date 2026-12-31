using IBT.Application.Features.HowItWorks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IBT.API.Controllers;

// Everything for the page that explains the recommender
[ApiController]
[Route("api")]
[Authorize]
public class HowItWorksController : ControllerBase
{
    private readonly ISender _sender;

    public HowItWorksController(ISender sender) => _sender = sender;

    [AllowAnonymous]
    [HttpGet("about")]
    public async Task<ActionResult<AboutDto>> GetAbout(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetAboutQuery(), cancellationToken));

    [HttpGet("compare")]
    public async Task<ActionResult<ComparisonDto>> Compare(
        [FromQuery(Name = "movie_id")] int movieId, CancellationToken cancellationToken)
        => Ok(await _sender.Send(new CompareMovieQuery(movieId), cancellationToken));

    // Login needed, because the test cases keep the server busy.
    [HttpGet("tests")]
    public async Task<ActionResult<TestCasesDto>> GetTestCases(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetTestCasesQuery(), cancellationToken));
}
