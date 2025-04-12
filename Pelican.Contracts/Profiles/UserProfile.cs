using AutoMapper;
using Pelican.Contracts.Dto.User;
using Pelican.Storage.Models;
using Pelican.Tools;

namespace Pelican.Contracts.Profiles;

public class UserProfile : Profile
{
    public UserProfile()
    {
        CreateMap<CreateUserDto, User>()
            .ForMember(dst => dst.Key, opt => 
                opt.MapFrom(src => SecurityTools.EncryptSha256(src.Password)));
        
        CreateMap<UpdateUserDto, User>()
            .ForMember(dst => dst.Key, opt => 
                opt.MapFrom((src, dst) => string.IsNullOrWhiteSpace(src.Password) ? dst.Key : SecurityTools.EncryptSha256(src.Password)))
            .ForMember(dst => dst.Birthday, opt => 
                opt.MapFrom((src, dst) => src.Birthday ?? dst.Birthday))
            .ForAllMembers(opt => 
                opt.Condition((src,dst, srcMember) => srcMember != null));
        
        CreateMap<User, UserInfoDto>();
    }
}