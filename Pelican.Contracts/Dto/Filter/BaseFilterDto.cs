namespace Pelican.Contracts.Dto.Filter;

/// <summary>
/// Базовый общий фильтр.
/// </summary>
public class BaseFilterDto
{
    /// <summary>
    /// Список необходимых идентификаторов.
    /// </summary>
    public ICollection<Guid> Ids { get; set; }
    
    /// <summary>
    /// Текст для фильтрации по соответствующим полям.
    /// </summary>
    public string Text { get; set; }
}