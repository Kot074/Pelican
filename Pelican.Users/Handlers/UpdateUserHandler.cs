using AutoMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Pelican.Storage.Models;
using Pelican.Storage.Repository;
using Pelican.Users.Requests;

namespace Pelican.Users.Handlers;

/// <summary>
/// Оброботчик для <see cref="UpdateUserRequest"/>
/// </summary>
public class UpdateUserHandler(
    IRepository<User> usersRepository, 
    IMapper mapper,
    ILogger<UpdateUserHandler> logger) : IRequestHandler<UpdateUserRequest>
{
    /// <inheritdoc />
    public async Task Handle(UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var dbUsers = await usersRepository.GetAsync();
        
        var dbUser = await dbUsers.FirstOrDefaultAsync(u => u.Id == request.User.Id, cancellationToken) ??
                     throw new KeyNotFoundException($"Пользователь с ID = {request.User.Id} не найден.");
        var newUser = mapper.Map(request.User, dbUser);
        
        await usersRepository.UpdateAsync(newUser);
        logger.LogInformation("Update user was successful.");
    }
}