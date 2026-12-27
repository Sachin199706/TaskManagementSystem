using MediatR;
using UserService.Application.Common.Exceptions;
using UserService.Application.Common.Interfaces;

namespace UserService.Application.Users;

public record UserContactDto(string Email, string DisplayName);

public record GetUserContactQuery(int Id) : IRequest<UserContactDto>;

public class GetUserContactQueryHandler(IUserRepository users) : IRequestHandler<GetUserContactQuery, UserContactDto>
{
    public async Task<UserContactDto> Handle(GetUserContactQuery query, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(query.Id, ct);
        if (user is not { IsActive: true }) throw new NotFoundException($"User {query.Id} was not found.");
        return new UserContactDto(user.Email, user.DisplayName);
    }
}
