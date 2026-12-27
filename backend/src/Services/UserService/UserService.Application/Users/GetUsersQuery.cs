using FluentValidation;
using MediatR;
using UserService.Application.Common;
using UserService.Application.Common.Interfaces;

namespace UserService.Application.Users;

public record UserDto(
    int Id, string Username, string Email, string DisplayName, string Role, bool IsActive, DateTime CreatedAt);

public record GetUsersQuery(int Page, int PageSize) : IRequest<PagedResult<UserDto>>;

public class GetUsersQueryValidator : AbstractValidator<GetUsersQuery>
{
    public GetUsersQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetUsersQueryHandler(IUserRepository users) : IRequestHandler<GetUsersQuery, PagedResult<UserDto>>
{
    public async Task<PagedResult<UserDto>> Handle(GetUsersQuery query, CancellationToken ct)
    {
        var (items, total) = await users.GetPageAsync(query.Page, query.PageSize, ct);
        var dtos = items.Select(u => new UserDto(
            u.Id, u.Username, u.Email, u.DisplayName, u.Role.ToString(), u.IsActive, u.CreatedAt)).ToList();
        return new PagedResult<UserDto>(dtos, total, query.Page, query.PageSize);
    }
}
