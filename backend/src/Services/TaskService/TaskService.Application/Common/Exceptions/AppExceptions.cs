namespace TaskService.Application.Common.Exceptions;

public class NotFoundException(string message) : Exception(message);

public class ConflictException(string message) : Exception(message);

public class ServiceUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
