using MediatR;
using UserService.Application.Common.Exceptions;
using UserService.Application.Common.Interfaces;

namespace UserService.Application.Users;

public record UserSummaryDto(int Id, string DisplayName);

public record GetActiveUserQuery(int Id) : IRequest<UserSummaryDto>;

public class GetActiveUserQueryHandler(IUserRepository users) : IRequestHandler<GetActiveUserQuery, UserSummaryDto>
{
    public async Task<UserSummaryDto> Handle(GetActiveUserQuery query, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(query.Id, ct);
        if (user is not { IsActive: true }) throw new NotFoundException($"User {query.Id} was not found.");
        return new UserSummaryDto(user.Id, user.DisplayName);
    }
}
