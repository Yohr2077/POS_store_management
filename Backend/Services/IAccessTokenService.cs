using Backend.Models;

namespace Backend.Services;

public interface IAccessTokenService
{
    AccessTokenResult CreateAccessToken(User user);
}
