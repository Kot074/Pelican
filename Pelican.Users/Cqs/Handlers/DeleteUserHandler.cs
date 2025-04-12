using MediatR;
using Microsoft.EntityFrameworkCore;
using Pelican.Storage.Database;
using Pelican.Storage.Models;
using Pelican.Storage.Repository;
using Pelican.Users.Cqs.Requests;

namespace Pelican.Users.Cqs.Handlers;

public class DeleteUserHandler(IRepository<User> usersRepository, ILogger<DeleteUserHandler> logger) : IRequestHandler<DeleteUserRequest>
{
    public async Task Handle(DeleteUserRequest request, CancellationToken cancellationToken)
    {
        var users = await usersRepository.GetAsync();
        var userForDelete = await users.FirstOrDefaultAsync(user => user.Id == request.UserId, cancellationToken: cancellationToken) ??
                            throw new KeyNotFoundException($"Пользователь с ID = {request.UserId} не найден.");

        await usersRepository.DeleteAsync(userForDelete);
    }
}