using IBT.Application.Features.Movies.DTOs;
using IBT.Application.Features.Movies.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IBT.API.Controllers;

[ApiController]
[Route("api/movies")]
[Authorize]
public class MoviesController : ControllerBase
{
    private readonly ISender _sender;

    public MoviesController(ISender sender) => _sender = sender;

    // Addresses that start with "/" are the same as in the old app and ignore "api/movies".
    [AllowAnonymous]
    [HttpGet("/api/genres")]
    public async Task<ActionResult<List<string>>> GetGenres(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetGenresQuery(), cancellationToken));

    [AllowAnonymous]
    [HttpGet("/api/showcase")]
    public async Task<ActionResult<List<string>>> GetShowcase(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetShowcaseQuery(), cancellationToken));

    [HttpGet("/api/grid")]
    public async Task<ActionResult<GridDto>> GetGrid(
        [FromQuery] int page = 0, CancellationToken cancellationToken = default)
        => Ok(await _sender.Send(new GetGridQuery(page), cancellationToken));

    [HttpGet("search")]
    public async Task<ActionResult<List<MovieDto>>> Search(
        [FromQuery] string q, CancellationToken cancellationToken)
        => Ok(await _sender.Send(new SearchMoviesQuery(q), cancellationToken));

    [HttpGet("{movieId:int}")]
    public async Task<ActionResult<MovieDetailDto>> GetDetail(int movieId, CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetMovieDetailQuery(movieId), cancellationToken));
}
