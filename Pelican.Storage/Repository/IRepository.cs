namespace Pelican.Storage.Repository;

/// <summary>
/// Репозиторий для взаимодействия с БД.
/// </summary>
/// <typeparam name="TEntity">Тип сущности базы данных.</typeparam>
public interface IRepository<TEntity>
{
    /// <summary>
    /// Создание новой сущности в базе данных.
    /// </summary>
    /// <param name="entity">Новая сущность.</param>
    public Task CreateAsync(TEntity entity);

    /// <summary>
    /// Чтение данных из БД с учетом фильтра.
    /// </summary>
    /// <returns>Массив данных типа <see cref="TEntity"/>.</returns>
    public Task<IQueryable<TEntity>> GetAsync();
    
    /// <summary>
    /// Обновление сущности в базе данных.
    /// </summary>
    /// <param name="entity">Сущность с обновленными данными.</param>
    public Task UpdateAsync(TEntity entity);
    
    /// <summary>
    /// Удаление сущности из базы данных.
    /// </summary>
    /// <param name="entity">Сущность, которая подлежит удалению.</param>
    public Task DeleteAsync(TEntity entity);
}