using FluentValidation;
using IBT.Application.Common.Interfaces;
using IBT.Application.Common.Models;
using IBT.Application.Common.Rules;
using IBT.Domain.Entities;
using IBT.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IBT.Application.Features.Auth.Commands;

// Public sign-up. There is deliberately no Roles field: new accounts are always normal users.
public record RegisterCommand(string Email, string DisplayName, int Age, string? Gender = null) : IRequest<Result>;

public class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public RegisterValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.DisplayName).Must(ViewerRules.IsValidName).WithMessage(ViewerRules.NameMessage);
        RuleFor(x => x.Age).InclusiveBetween(ViewerRules.MinAge, ViewerRules.MaxAge).WithMessage(ViewerRules.AgeMessage);
        RuleFor(x => x.Gender).Must(ViewerRules.IsValidGender).WithMessage(ViewerRules.GenderMessage);
    }
}

public class RegisterHandler : IRequestHandler<RegisterCommand, Result>
{
    private readonly IApplicationDbContext _context;

    public RegisterHandler(IApplicationDbContext context) => _context = context;

    public async Task<Result> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLower();

        // IgnoreQueryFilters also sees deleted users, whose emails are still reserved.
        // An existing account is never changed here, or anyone could change another viewer's age.
        if (!await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == email, cancellationToken))
        {
            _context.Users.Add(new User
            {
                Email = email,
                FirstName = request.DisplayName.Trim(),
                LastName = "Viewer",   // the template requires a last name; the app never shows it
                Age = request.Age,
                Gender = string.IsNullOrEmpty(request.Gender) ? null : request.Gender,
                Roles = UserRole.User
            });
            await _context.SaveChangesAsync(cancellationToken);
        }

        // Same answer either way, so nobody can use this to find out who has an account.
        return Result.Ok("Account ready. You can now ask for a login link.");
    }
}
