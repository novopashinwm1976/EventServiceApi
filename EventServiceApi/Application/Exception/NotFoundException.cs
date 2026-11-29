/// <summary>
/// Исключение, если элемент не найден в БД
/// </summary>
public class NotFoundException : Exception
{
    /// <summary>
    /// Конструктор исключения
    /// </summary>
    /// <param name="message">сообщение</param>
    public NotFoundException(string message) : base(message) 
    { 
    }
}
