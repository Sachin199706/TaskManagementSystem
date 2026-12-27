namespace TaskService.Application.Common.Interfaces;

public interface ICurrentUser
{
    int Id { get; }
    bool IsAdmin { get; }
}
