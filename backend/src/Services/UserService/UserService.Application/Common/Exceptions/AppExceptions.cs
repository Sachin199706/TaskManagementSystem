namespace UserService.Application.Common.Exceptions;

public class NotFoundException(string message) : Exception(message);

public class ConflictException(string message) : Exception(message);

public class AuthenticationFailedException(string message) : Exception(message);
