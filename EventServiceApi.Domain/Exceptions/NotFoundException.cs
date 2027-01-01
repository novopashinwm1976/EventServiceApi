namespace EventServiceApi.Domain.Exceptions;

/// <summary>
/// Исключение, если элемент не найден в БД
/// </summary>
/// <remarks>
/// Конструктор исключения
/// </remarks>
/// <param name="message">сообщение</param>
public class NotFoundException(string message) : Exception(message);