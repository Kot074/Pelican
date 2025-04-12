using AutoMapper;
using MediatR;
using Pelican.Storage.Models;
using Pelican.Storage.Repository;
using Pelican.Users.Cqs.Requests;

namespace Pelican.Users.Cqs.Handlers;

public class CreateUserHandler(IRepository<User> usersRepository, IMapper mapper) : IRequestHandler<CreateUserRequest>
{
    public async Task Handle(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var newUser = mapper.Map<User>(request.User);
        await usersRepository.CreateAsync(newUser);
    }
}