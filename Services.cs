using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using WFParser.Data;
using WFParser.Models;

namespace WFParser.Services;

public class UserService
{
    private readonly AppDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher;

    public UserService(AppDbContext db)
    {
        _db = db;
        _passwordHasher = new PasswordHasher<User>();
    }


    public async Task<User> CreateUser(string login, string password)
    {
        login = login.Trim();

        if (string.IsNullOrWhiteSpace(login))
        {
            throw new ArgumentException("Логин не может быть пустым");
        }

        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Пароль не может быть пустым");
        }

        if (password.Length < 8)
        {
            throw new ArgumentException(
                "Пароль должен содержать не менее 8 символов");
        }

        if (!System.Text.RegularExpressions.Regex.IsMatch(password, "[A-Z]"))
        {
            throw new ArgumentException(
                "Пароль должен содержать хотя бы одну заглавную латинскую букву");
        }

        if (!System.Text.RegularExpressions.Regex.IsMatch(password, "[0-9]"))
        {
            throw new ArgumentException(
                "Пароль должен содержать хотя бы одну цифру");
        }

        if (!System.Text.RegularExpressions.Regex.IsMatch(password, "[^a-zA-Z0-9]"))
        {
            throw new ArgumentException(
                "Пароль должен содержать хотя бы один специальный символ");
        }

        var normalizedLogin = login.ToLowerInvariant();

        var existingUser = await _db.Users
            .FirstOrDefaultAsync(x => x.Login.ToLower() == normalizedLogin);

        if (existingUser != null)
        {
            throw new InvalidOperationException(
                "Пользователь с таким логином уже существует");
        }

        var user = new User
        {
            Login = login,
            PasswordHash = string.Empty
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return user;
    }


    public async Task<User?> AuthenticateUser(string login, string password)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(x => x.Login == login.Trim());

        if (user == null)
        {
            return null;
        }

        var result = _passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            password);

        if (result == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return user;
    }

}

public class UserWeaponService
{
    private readonly AppDbContext _db;

    public UserWeaponService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<UserWeapon> AddWeapon(
        int userId,
        int weaponId,
        int maxPrice)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(x => x.Id == userId);

        if (user == null)
        {
            throw new Exception("Пользователь не найден");
        }

        var weapon = await _db.Weapons
            .FirstOrDefaultAsync(x => x.Id == weaponId);

        if (weapon == null)
        {
            throw new Exception("Оружие не найдено");
        }

        var existing = await _db.UserWeapons
            .FirstOrDefaultAsync(x =>
                x.UserId == userId &&
                x.WeaponId == weaponId);

        if (existing != null)
        {
            throw new Exception(
                "Это оружие уже отслеживается пользователем");
        }

        var userWeapon = new UserWeapon
        {
            UserId = userId,
            WeaponId = weaponId,
            Enabled = true,
            MaxPrice = maxPrice
        };

        _db.UserWeapons.Add(userWeapon);

        await _db.SaveChangesAsync();

        return userWeapon;
    }

    public async Task<List<UserWeapon>> GetUserWeapons(int userId)
    {
        return await _db.UserWeapons
            .Include(x => x.Weapon)
            .Where(x => x.UserId == userId)
            .ToListAsync();
    }

    public async Task<UserWeapon> UpdateWeapon(
    int userId,
    int weaponId,
    int maxPrice,
    bool enabled)
    {
        var userWeapon = await _db.UserWeapons
            .FirstOrDefaultAsync(x =>
                x.UserId == userId &&
                x.WeaponId == weaponId);

        if (userWeapon == null)
        {
            throw new Exception(
                "Оружие не отслеживается этим пользователем");
        }

        userWeapon.MaxPrice = maxPrice;
        userWeapon.Enabled = enabled;

        await _db.SaveChangesAsync();

        return userWeapon;
    }

    public async Task<bool> RemoveWeapon(int userId, int weaponId)
    {
        var deleted = await _db.UserWeapons
            .Where(x => x.UserId == userId && x.WeaponId == weaponId)
            .ExecuteDeleteAsync();

        return deleted > 0;
    }

    public async Task<List<Lot>> GetMatchingLots(int userId)
    {
        var userWeapons = await _db.UserWeapons
            .Include(x => x.Weapon)
            .Where(x => x.UserId == userId && x.Enabled)
            .ToListAsync();

        var result = new List<Lot>();

        foreach (var userWeapon in userWeapons)
        {
            var lots = await _db.Lots
                .Where(x =>
                    x.WeaponId == userWeapon.WeaponId &&
                    x.Price <= userWeapon.MaxPrice)
                .OrderBy(x => x.Price)
                .ToListAsync();

            result.AddRange(lots);
        }

        return result;
    }

    public async Task<List<string>> GetTrackedWeaponSlugs()
    {
        return await _db.UserWeapons
            .Where(x => x.Enabled)
            .Include(x => x.Weapon)
            .Select(x => x.Weapon.Slug)
            .Distinct()
            .ToListAsync();
    }
}

public class WeaponService
{
    private readonly AppDbContext _db;
    private readonly WarframeMarketService _warframeMarketService;

    public WeaponService(
        AppDbContext db,
        WarframeMarketService warframeMarketService)
    {
        _db = db;
        _warframeMarketService = warframeMarketService;
    }

    public async Task UpdateWeapons()
    {
        var weapons = await _warframeMarketService.GetRivenWeapons();

        foreach (var weapon in weapons)
        {
            var savedWeapon = await _db.Weapons
                .FirstOrDefaultAsync(x => x.Slug == weapon.Slug);

            if (savedWeapon == null)
            {
                savedWeapon = new Weapon { Slug = weapon.Slug };
                _db.Weapons.Add(savedWeapon);
            }

            savedWeapon.Name = weapon.I18n.En.Name;
            savedWeapon.Group = weapon.Group;
            savedWeapon.RivenType = weapon.RivenType;
            savedWeapon.Disposition = weapon.Disposition;
            savedWeapon.ReqMasteryRank = weapon.ReqMasteryRank;
        }

        await _db.SaveChangesAsync();
    }
    public async Task<List<Weapon>> GetAllWeapons()
    {
        return await _db.Weapons
            .OrderBy(x => x.Name)
            .ToListAsync();
    }


    public async Task UpdateLots(string weaponSlug)
    {
        var weapon = await _db.Weapons
            .FirstOrDefaultAsync(x => x.Slug == weaponSlug);

        if (weapon == null)
            throw new Exception(
                $"Оружие '{weaponSlug}' не найдено в базе данных");

        var auctions = await _warframeMarketService.GetRivenAuctions(weaponSlug);
        var activeAuctions = auctions
            .Where(x => x.BuyoutPrice > 0 &&
                (x.Owner.Status == "online" || x.Owner.Status == "ingame"))
            .ToList();

        var savedLots = await _db.Lots
            .Where(x => x.WeaponId == weapon.Id)
            .ToDictionaryAsync(x => x.AuctionId);

        var activeIds = activeAuctions.Select(x => x.Id).ToHashSet();
        _db.Lots.RemoveRange(savedLots.Values.Where(lot => !activeIds.Contains(lot.AuctionId)));

        foreach (var auction in activeAuctions)
        {
            if (!savedLots.TryGetValue(auction.Id, out var lot))
            {
                lot = new Lot { AuctionId = auction.Id, WeaponId = weapon.Id };
                _db.Lots.Add(lot);
            }

            lot.SellerName = auction.Owner.IngameName;
            lot.Price = auction.BuyoutPrice;
            lot.Status = auction.Owner.Status;
            lot.CheckedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
    }


    public async Task<List<Lot>> GetLots(string weaponSlug)
    {
        return await _db.Lots
            .Include(x => x.Weapon)
            .Where(x => x.Weapon.Slug == weaponSlug)
            .OrderBy(x => x.Price)
            .ToListAsync();
    }
}

public class WarframeMarketService
{
    private readonly HttpClient _httpClient;

    public WarframeMarketService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<MarketWeapon>> GetRivenWeapons()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://api.warframe.market/v2/riven/weapons"
        );

        request.Headers.Add("Accept", "application/json");
        request.Headers.Add("Language", "en");
        request.Headers.Add("User-Agent", "WFGUI/1.0 (personal market tracker)");

        using var response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            throw new Exception(
                $"HTTP status {(int)response.StatusCode}"
            );
        }

        var body = await response.Content.ReadAsStringAsync();

        var result = JsonSerializer.Deserialize<WeaponsResponse>(body);

        if (result == null)
        {
            throw new Exception("Не удалось обработать ответ Warframe Market");
        }

        return result.Data;
    }

    public async Task<List<Auction>> GetRivenAuctions(string slug)
    {
        var url =
            "https://api.warframe.market/v1/auctions/search" +
            "?type=riven" +
            "&sort_by=price_asc" +
            $"&weapon_url_name={Uri.EscapeDataString(slug)}";

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            url
        );

        request.Headers.Add("Accept", "application/json");
        request.Headers.Add("Language", "ru");
        request.Headers.Add("Platform", "pc");
        request.Headers.Add("Crossplay", "true");
        request.Headers.Add(
            "User-Agent",
            "WFGUI/1.0 (personal market tracker)"
        );

        using var response = await _httpClient.SendAsync(request);

        var body = await response.Content.ReadAsStringAsync();

        if (body == "temporary limited")
        {
            throw new Exception("temporary limited");
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new Exception(
                $"HTTP status {(int)response.StatusCode}"
            );
        }

        var result = JsonSerializer.Deserialize<AuctionsResponse>(body);

        if (result == null)
        {
            throw new Exception("Не удалось обработать ответ Warframe Market");
        }

        return result.Payload.Auctions;
    }
}

public class MarketMonitor : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MarketMonitor> _logger;

    public MarketMonitor(
        IServiceScopeFactory scopeFactory,
        ILogger<MarketMonitor> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();

                var userWeaponService =
                    scope.ServiceProvider
                        .GetRequiredService<UserWeaponService>();

                var weaponService =
                    scope.ServiceProvider
                        .GetRequiredService<WeaponService>();

                var weaponSlugs = await userWeaponService.GetTrackedWeaponSlugs();

                _logger.LogInformation(
                    "Найдено отслеживаемых оружий: {Count}",
                    weaponSlugs.Count);

                foreach (var slug in weaponSlugs)
                {
                    if (stoppingToken.IsCancellationRequested)
                    {
                        break;
                    }

                    _logger.LogInformation(
                        "Обновление лотов: {Weapon}",
                        slug);

                    try
                    {
                        await weaponService.UpdateLots(slug);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Ошибка обновления лотов: {Weapon}",
                            slug);
                    }

                    await Task.Delay(
                        TimeSpan.FromSeconds(12),
                        stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Ошибка фонового мониторинга");
            }

            await Task.Delay(
                TimeSpan.FromSeconds(12),
                stoppingToken);
        }
    }
}
