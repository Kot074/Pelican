using AutoMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Pelican.Contracts.Dto.User;
using Pelican.Storage.Models;
using Pelican.Storage.Repository;
using Pelican.Users.Cqs.Requests;

namespace Pelican.Users.Cqs.Handlers;

public class GetUsersHandler(
    IRepository<User> usersRepository, 
    IMapper mapper,
    ILogger<GetUsersHandler> logger) 
    : IRequestHandler<GetUsersRequest, ICollection<UserInfoDto>>
{
    public async Task<ICollection<UserInfoDto>> Handle(GetUsersRequest request, CancellationToken cancellationToken)
    {
        var users = await usersRepository.GetAsync();
        var userInfos = users.Select(user => mapper.Map<UserInfoDto>(user));
        
        return await userInfos.ToArrayAsync(cancellationToken);
    }
}