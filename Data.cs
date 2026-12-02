using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;
using WFParser.Models;

namespace WFParser.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }

        public DbSet<Weapon> Weapons { get; set; }

        public DbSet<UserWeapon> UserWeapons { get; set; }

        public DbSet<Lot> Lots { get; set; }
    }
}

namespace WFParser.Models
{
    public class User
    {
        public int Id { get; set; }

        public string Login { get; set; }

        public string PasswordHash { get; set; }

        public List<UserWeapon> UserWeapons { get; set; }
    }

    public class Weapon
    {
        public int Id { get; set; }

        public string Slug { get; set; }

        public string Name { get; set; }

        public string Group { get; set; }

        public string RivenType { get; set; }

        public double Disposition { get; set; }

        public int ReqMasteryRank { get; set; }

        public List<UserWeapon> UserWeapons { get; set; }
    }

    public class UserWeapon
    {
        public int Id { get; set; }

        public int UserId { get; set; }

        public int WeaponId { get; set; }

        public bool Enabled { get; set; }

        public int MaxPrice { get; set; }

        public User User { get; set; }

        public Weapon Weapon { get; set; }
    }

    public class Lot
    {
        public int Id { get; set; }

        public string AuctionId { get; set; }

        public int WeaponId { get; set; }

        public string SellerName { get; set; }

        public int Price { get; set; }

        public string Status { get; set; }

        public DateTime CheckedAt { get; set; }

        public Weapon Weapon { get; set; }
    }

    public class MarketWeapon
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("slug")]
        public string Slug { get; set; }

        [JsonPropertyName("group")]
        public string Group { get; set; }

        [JsonPropertyName("rivenType")]
        public string RivenType { get; set; }

        [JsonPropertyName("disposition")]
        public double Disposition { get; set; }

        [JsonPropertyName("reqMasteryRank")]
        public int ReqMasteryRank { get; set; }

        [JsonPropertyName("i18n")]
        public I18n I18n { get; set; }
    }

    public class WeaponsResponse
    {
        [JsonPropertyName("data")]
        public List<MarketWeapon> Data { get; set; }
    }

    public class I18n
    {
        [JsonPropertyName("en")]
        public English En { get; set; }
    }

    public class English
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }
    }


    public class AuctionsResponse
    {
        [JsonPropertyName("payload")]
        public Payload Payload { get; set; }
    }

    public class Payload
    {
        [JsonPropertyName("auctions")]
        public List<Auction> Auctions { get; set; }
    }

    public class Auction
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("starting_price")]
        public int StartingPrice { get; set; }

        [JsonPropertyName("buyout_price")]
        public int BuyoutPrice { get; set; }

        [JsonPropertyName("visible")]
        public bool Visible { get; set; }

        [JsonPropertyName("closed")]
        public bool Closed { get; set; }

        [JsonPropertyName("crossplay")]
        public bool Crossplay { get; set; }

        [JsonPropertyName("owner")]
        public AuctionOwner Owner { get; set; }

        [JsonPropertyName("item")]
        public AuctionItem Item { get; set; }
    }

    public class AuctionOwner
    {
        [JsonPropertyName("ingame_name")]
        public string IngameName { get; set; }

        [JsonPropertyName("status")]
        public string Status { get; set; }

        [JsonPropertyName("reputation")]
        public int Reputation { get; set; }
    }

    public class AuctionItem
    {
        [JsonPropertyName("mod_rank")]
        public int ModRank { get; set; }

        [JsonPropertyName("mastery_level")]
        public int MasteryLevel { get; set; }

        [JsonPropertyName("polarity")]
        public string Polarity { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("weapon_url_name")]
        public string WeaponName { get; set; }

        [JsonPropertyName("re_rolls")]
        public int ReRolls { get; set; }

        [JsonPropertyName("attributes")]
        public List<Attribute> Attributes { get; set; }
    }

    public class Attribute
    {
        [JsonPropertyName("value")]
        public double Value { get; set; }

        [JsonPropertyName("positive")]
        public bool Positive { get; set; }

        [JsonPropertyName("url_name")]
        public string URLName { get; set; }
    }
}
