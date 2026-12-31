using IBT.Application.Common.Models;
using IBT.Application.Features.Profile.Commands;
using IBT.Application.Features.Profile.DTOs;
using IBT.Application.Features.Profile.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IBT.API.Controllers;

[ApiController]
[Route("api/me")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly ISender _sender;

    public ProfileController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ProfileDto>> GetMyProfile(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new GetMyProfileQuery(), cancellationToken));

    [HttpPatch]
    public async Task<ActionResult<Result<ProfileDto>>> UpdateMyProfile(
        UpdateMyProfileCommand command, CancellationToken cancellationToken)
        => Ok(await _sender.Send(command, cancellationToken));

    [HttpDelete]
    public async Task<ActionResult<Result>> DeleteMyAccount(CancellationToken cancellationToken)
        => Ok(await _sender.Send(new DeleteMyAccountCommand(), cancellationToken));
}
