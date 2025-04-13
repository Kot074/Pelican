using AutoMapper;
using MediatR;
using Pelican.Storage.Models;
using Pelican.Storage.Repository;
using Pelican.Users.Requests;

namespace Pelican.Users.Handlers;

/// <summary>
/// Оброботчик для <see cref="CreateUserRequest"/>
/// </summary>
public class CreateUserHandler(IRepository<User> usersRepository, IMapper mapper) : IRequestHandler<CreateUserRequest>
{
    /// <inheritdoc />
    public async Task Handle(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var newUser = mapper.Map<User>(request.User);
        await usersRepository.CreateAsync(newUser);
    }
}