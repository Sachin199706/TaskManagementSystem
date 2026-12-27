using FluentValidation;

namespace TaskService.Application.Tasks;

public class TaskInputValidator : AbstractValidator<TaskInput>
{
    public TaskInputValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.DueDate).NotEmpty();
        RuleFor(x => x.Priority).IsInEnum().WithMessage("Priority must be Low, Medium, High or Urgent.");
        RuleFor(x => x.Tags).Must(t => t is null || t.Count <= 20).WithMessage("A task can have at most 20 tags.");
        RuleForEach(x => x.Tags).NotEmpty().MaximumLength(50);
    }
}
