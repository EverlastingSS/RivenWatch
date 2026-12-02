using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using WFParser.Services;

namespace WFParser.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly UserService _userService;
    private readonly IConfiguration _configuration;

    public UsersController(
        UserService userService,
        IConfiguration configuration)
    {
        _userService = userService;
        _configuration = configuration;
    }

    [HttpPost]
    public async Task<IActionResult> CreateUser(
        [FromBody] Credentials request)
    {
        try
        {
            var user = await _userService.CreateUser(
                request.Login,
                request.Password
            );

            return Ok(new { user.Id, user.Login });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }


    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] Credentials request)
    {
        var user = await _userService.AuthenticateUser(
            request.Login,
            request.Password
        );

        if (user == null)
        {
            return Unauthorized(new
            {
                error = "Неверный логин или пароль"
            });
        }

        var key = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Не задан Jwt:Key");

        var issuer = _configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("Не задан Jwt:Issuer");

        var audience = _configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException("Не задан Jwt:Audience");

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Login)
        };

        var signingKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(key));

        var credentials = new SigningCredentials(
            signingKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: credentials);

        var tokenString = new JwtSecurityTokenHandler()
            .WriteToken(token);

        return Ok(new
        {
            user.Id,
            user.Login,
            token = tokenString,
            expiresAt = token.ValidTo
        });
    }

}

public class Credentials
{
    public string Login { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

[ApiController]
[Authorize]
[Route("api/users/{userId}/weapons")]
public class UserWeaponsController : ControllerBase
{
    private readonly UserWeaponService _userWeaponService;

    public UserWeaponsController(UserWeaponService userWeaponService)
    {
        _userWeaponService = userWeaponService;
    }

    private int GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        return int.Parse(userId!);
    }

    [HttpPost]
    public async Task<IActionResult> AddWeapon(
        [FromBody] AddWeaponRequest request)
    {
        try
        {
            var userWeapon = await _userWeaponService.AddWeapon(
                GetCurrentUserId(),
                request.WeaponId,
                request.MaxPrice
            );

            return Ok(new
            {
                userWeapon.Id,
                userWeapon.UserId,
                userWeapon.WeaponId,
                userWeapon.Enabled,
                userWeapon.MaxPrice
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new
            {
                error = ex.Message
            });
        }
    }


    [HttpGet]
    public async Task<IActionResult> GetWeapons()
    {
        var weapons = await _userWeaponService.GetUserWeapons(GetCurrentUserId());

        var result = weapons.Select(x => new
        {
            id = x.Id,
            weaponId = x.WeaponId,
            weaponName = x.Weapon.Name,
            weaponSlug = x.Weapon.Slug,
            enabled = x.Enabled,
            maxPrice = x.MaxPrice
        });

        return Ok(result);
    }

    [HttpPut("{weaponId}")]
    public async Task<IActionResult> UpdateWeapon(
        int weaponId,
        [FromBody] UpdateWeaponRequest request)
    {
        try
        {
            var userWeapon = await _userWeaponService.UpdateWeapon(
                GetCurrentUserId(),
                weaponId,
                request.MaxPrice,
                request.Enabled
            );

            return Ok(new
            {
                userWeapon.Id,
                userWeapon.UserId,
                userWeapon.WeaponId,
                userWeapon.Enabled,
                userWeapon.MaxPrice
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new
            {
                error = ex.Message
            });
        }
    }

    [HttpDelete("{weaponId}")]
    public async Task<IActionResult> RemoveWeapon(int weaponId)
    {
        var removed = await _userWeaponService.RemoveWeapon(
            GetCurrentUserId(),
            weaponId);

        if (!removed)
        {
            return NotFound(new { error = "Оружие отсутствует в списке отслеживания" });
        }

        return NoContent();
    }

    public class UpdateWeaponRequest
    {
        public int MaxPrice { get; set; }

        public bool Enabled { get; set; }
    }

    [HttpGet("/api/users/{userId}/lots")]
    public async Task<IActionResult> GetMatchingLots()
    {
        try
        {
            var lots = await _userWeaponService.GetMatchingLots(GetCurrentUserId());

            var result = lots.Select(x => new
            {
                id = x.Id,
                auctionId = x.AuctionId,
                weaponId = x.WeaponId,
                weaponName = x.Weapon.Name,
                sellerName = x.SellerName,
                price = x.Price,
                status = x.Status,
                checkedAt = x.CheckedAt
            });

            return Ok(result);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                error = ex.Message
            });
        }
    }
}

public class AddWeaponRequest
{
    public int WeaponId { get; set; }

    public int MaxPrice { get; set; }

}

[ApiController]
[Route("api/weapons")]
public class WeaponsController : ControllerBase
{
    private readonly WarframeMarketService _warframeMarketService;
    private readonly WeaponService _weaponService;

    public WeaponsController(
        WarframeMarketService warframeMarketService,
        WeaponService weaponService)
    {
        _warframeMarketService = warframeMarketService;
        _weaponService = weaponService;
    }

    [HttpGet]
    public async Task<IActionResult> GetWeapons()
    {
        try
        {
            var weapons =
                await _warframeMarketService.GetRivenWeapons();

            return Ok(weapons);
        }
        catch (Exception ex)
        {
            return StatusCode(
                500,
                new
                {
                    error = ex.Message
                }
            );
        }
    }

    [HttpGet("{slug}/auctions")]
    public async Task<IActionResult> GetAuctions(string slug)
    {
        try
        {
            var auctions =
                await _warframeMarketService.GetRivenAuctions(slug);

            return Ok(auctions);
        }
        catch (Exception ex)
        {
            return StatusCode(
                500,
                new
                {
                    error = ex.Message
                }
            );
        }
    }

    [HttpPost("update")]
    public async Task<IActionResult> UpdateWeapons()
    {
        try
        {
            await _weaponService.UpdateWeapons();

            return Ok(new
            {
                message = "Оружие успешно обновлено"
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                error = ex.Message
            });
        }
    }

    [HttpGet("database")]
    public async Task<IActionResult> GetDatabaseWeapons()
    {
        var weapons = await _weaponService.GetAllWeapons();

        return Ok(weapons);
    }

    [HttpPost("{slug}/update-lots")]
    public async Task<IActionResult> UpdateLots(string slug)
    {
        try
        {
            await _weaponService.UpdateLots(slug);

            return Ok(new
            {
                message = $"Лоты для {slug} успешно обновлены"
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                error = ex.Message
            });
        }
    }

    [HttpGet("{slug}/lots")]
    public async Task<IActionResult> GetLots(string slug)
    {
        try
        {
            var lots = await _weaponService.GetLots(slug);

            return Ok(lots);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                error = ex.Message
            });
        }
    }
}
