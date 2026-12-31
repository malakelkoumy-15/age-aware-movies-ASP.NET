using IBT.Application.Common.Models;
using IBT.Application.Features.Movies.DTOs;
using IBT.Application.Features.Ratings.Commands;
using IBT.Application.Features.Ratings.DTOs;
using IBT.Application.Features.Ratings.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IBT.API.Controllers;

// Every address works on the logged-in viewer's own ratings.
[ApiController]
[Route("api/ratings")]
[Authorize]
public class RatingsController : ControllerBase
{
    private readonly ISender _sender;

    public RatingsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<List<MovieDto>>> GetMyRatings(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetMyRatingsQuery(), cancellationToken));

    [HttpPut("{movieId:int}")]
    public async Task<ActionResult<Result<RatingDto>>> Rate(
        int movieId, RateRequest request, CancellationToken cancellationToken)
        => Ok(await _sender.Send(new RateMovieCommand(movieId, request.Action), cancellationToken));

    [HttpDelete("{movieId:int}")]
    public async Task<ActionResult<Result>> Remove(int movieId, CancellationToken cancellationToken)
        => Ok(await _sender.Send(new RemoveRatingCommand(movieId), cancellationToken));

    [HttpDelete]
    public async Task<ActionResult<Result>> Clear(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new ClearRatingsCommand(), cancellationToken));
}
