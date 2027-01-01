namespace EventServiceApi.Domain.Exceptions;

/// <summary>
/// Выбрасывается, когда недостаточно прав для выполнения операции
/// </summary>
/// <param name="message"></param>
public class ForbiddenException(string message = "Недостаточно прав для выполнения операции")
    : Exception(message)
{ }