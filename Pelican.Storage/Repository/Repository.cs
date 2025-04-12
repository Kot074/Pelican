using Microsoft.EntityFrameworkCore;

namespace Pelican.Storage.Repository;

public class Repository<TEntity>(DbContext dbContext) : IRepository<TEntity> where TEntity : class
{
    public Task CreateAsync(TEntity entity)
    {
        dbContext.Add(entity);
        return dbContext.SaveChangesAsync();
    }

    public Task<IQueryable<TEntity>> GetAsync()
    {
        return Task.FromResult(dbContext.Set<TEntity>().AsQueryable());
    }

    public Task UpdateAsync(TEntity entity)
    {
        dbContext.Update(entity);
        return dbContext.SaveChangesAsync();
    }

    public Task DeleteAsync(TEntity entity)
    {
        dbContext.Remove(entity);
        return dbContext.SaveChangesAsync();
    }
}