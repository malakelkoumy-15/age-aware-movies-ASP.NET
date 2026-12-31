using FluentValidation;
using IBT.Application.Common.Exceptions;
using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Models;
using IBT.Application.Common.Rules;
using IBT.Application.Features.Profile.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Profile.Commands;

// Left out = unchanged. An empty gender means "prefer not to say".
public record UpdateMyProfileCommand(int? Age = null, string? Gender = null) : IRequest<Result<ProfileDto>>;

public class UpdateMyProfileValidator : AbstractValidator<UpdateMyProfileCommand>
{
    public UpdateMyProfileValidator()
    {
        RuleFor(x => x.Age).InclusiveBetween(ViewerRules.MinAge, ViewerRules.MaxAge).WithMessage(ViewerRules.AgeMessage);
        RuleFor(x => x.Gender).Must(ViewerRules.IsValidGender).WithMessage(ViewerRules.GenderMessage);
    }
}

public class UpdateMyProfileHandler : IRequestHandler<UpdateMyProfileCommand, Result<ProfileDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public UpdateMyProfileHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result<ProfileDto>> Handle(UpdateMyProfileCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == _currentUser.UserId && u.IsActive, cancellationToken)
            ?? throw new NotFoundException("Account", _currentUser.UserId);

        if (request.Age is { } age) user.Age = age;
        if (request.Gender is { } gender) user.Gender = gender == "" ? null : gender;
        await _context.SaveChangesAsync(cancellationToken);

        return Result<ProfileDto>.Ok(
            ProfileDto.From(user, await _context.GetRatedFilmsAsync(user.Id, cancellationToken)));
    }
}
