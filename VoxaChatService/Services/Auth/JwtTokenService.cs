
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace VoxaChatService.Services.Auth;

public class JwtOptions
{
    public string Issuer { get; init; } = default!;
    public string Audience { get; init; } = default!;
    public string Key { get; init; } = default!;
    public int AccessTokenMinutes { get; init; }
    public int RefreshTokenDays { get; init; }
}

public interface IJwtTokenService
{
    (string accessToken, DateTime expires) CreateAccessToken(Guid userId, string username);
    string CreateRefreshToken();
}

public class JwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _opt;
    private readonly byte[] _key;

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        _opt = options.Value;
        _key = Encoding.UTF8.GetBytes(_opt.Key);
    }

    public (string accessToken, DateTime expires) CreateAccessToken(Guid userId, string username)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, username)
        };

        var creds = new SigningCredentials(new SymmetricSecurityKey(_key), SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(_opt.AccessTokenMinutes);

        var token = new JwtSecurityToken(
            issuer: _opt.Issuer,
            audience: _opt.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires,
            signingCredentials: creds
        );

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        return (jwt, expires);
    }

    public string CreateRefreshToken()
    {
        // ساده: GUID؛ در عمل بهتر: RNGCryptoServiceProvider
        return Convert.ToBase64String(Guid.NewGuid().ToByteArray());
    }
}
