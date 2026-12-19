using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RetroGameStore.Models;

namespace RetroGameStore.Data;

public static class DemoData
{
    public const string DemoPassword = "RetroDemo!2026";

    public static async Task InitializeAsync(IServiceProvider services, bool development)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "Administrator", "Customer" })
        {
            if (!await roles.RoleExistsAsync(role))
                EnsureSuccess(await roles.CreateAsync(new IdentityRole(role)));
        }
        if (!development) return;

        await EnsureUser("admin@retro.example", "Administrator");
        await EnsureUser("customer1@retro.example", "Customer");
        await EnsureUser("customer2@retro.example", "Customer");

        // Titles are taken from the supplied class project's product image filenames.
        // Categories, descriptions and CAD prices are sample values.
        var catalog = new (string Name, string Category, double Price, string Photo, string Description)[]
        {
            ("Asteroids", "Arcade", 24.99, "3a73f130-3e4d-44f2-9119-bcf8033fe22a.asteroids.png", "Pilot a spaceship through a field of asteroids."),
            ("Space Invaders", "Arcade", 29.99, "02cd94bf-ab40-4f51-8b3c-420abd74d731.space-invaders.png", "Defend against waves of invading aliens."),
            ("Donkey Kong", "Arcade", 34.99, "42eceaca-90a5-4b2b-a2a8-0d3a4c406aa6.donkey-kong.png", "Climb platforms and dodge obstacles in this arcade classic."),
            ("Super Mario Bros.", "Platformer", 39.99, "88215a4f-3132-4cd2-842c-a1d2501a14fd.super-mario-bros.png", "Explore the Mushroom Kingdom in a classic side-scrolling adventure."),
            ("Sonic the Hedgehog", "Platformer", 34.99, "db31de38-c813-4968-a053-6518d3e2c828.sonic-the-hedgehog.png", "Race through colourful stages in a fast-paced platform game."),
            ("Castlevania", "Action & Adventure", 44.99, "1f6cac7b-5fa0-4e7f-849e-2ef295782ba7.castlevania.png", "Explore Dracula's castle in a classic action platformer."),
            ("The Legend of Zelda", "Action & Adventure", 49.99, "e6acd253-8367-48b3-a7bf-5263afaeb66e.legend-of-zelda.png", "Explore dungeons and discover secrets throughout Hyrule."),
            ("Final Fantasy", "Role-playing", 44.99, "5e757145-ce57-4cd9-9cd4-113700856837.final-fantasy.png", "Gather a party and embark on a turn-based fantasy adventure."),
            ("Pokemon", "Role-playing", 49.99, "680578bb-fe5b-48d2-b7c4-941155276a72.pokemon.png", "Collect and train creatures while exploring a new world."),
            ("Minesweeper", "Puzzle", 9.99, "8db30e83-3a8e-4090-9b83-03f79bca7ad5.minesweeper.png", "Use logic to uncover tiles without hitting a mine."),
            ("Tetris", "Puzzle", 19.99, "ea94fe57-db83-49c3-ba65-7dbe80ac0d72.tetris.png", "Arrange falling blocks and complete horizontal lines.")
        };

        if (!await db.Products.AnyAsync())
        {
            foreach (var name in catalog.Select(p => p.Category).Distinct())
                if (!await db.Categories.AnyAsync(c => c.Name == name))
                    db.Categories.Add(new Category { Name = name });
            await db.SaveChangesAsync();
            var categories = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.Id);
            db.Products.AddRange(catalog.Select(p => new Product
            {
                Name = p.Name, CategoryId = categories[p.Category], Price = p.Price,
                Photo = p.Photo, Description = p.Description
            }));
            await db.SaveChangesAsync();
        }

        if (!await db.Orders.AnyAsync())
        {
            var products = await db.Products.OrderBy(p => p.Id).ToListAsync();
            if (products.Count > 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    var userNumber = i % 2 + 1;
                    var first = products[i % products.Count];
                    var second = products[(i + 3) % products.Count];
                    var lines = new List<OrderDetail>
                    {
                        new() { ProductId = first.Id, Quantity = 1, Price = first.Price },
                        new() { ProductId = second.Id, Quantity = i % 2 + 1, Price = second.Price }
                    };
                    db.Orders.Add(new Order
                    {
                        OrderDate = DateTime.Today.AddDays(-6 + i),
                        FirstName = userNumber == 1 ? "Alex" : "Jordan", LastName = "Demo",
                        Address = "100 Demo Street", City = "Barrie", Province = "ON",
                        PostalCode = "L4M 1A1", Phone = "705-555-0100",
                        CustomerId = $"customer{userNumber}@retro.example",
                        OrderTotal = Math.Round(lines.Sum(l => l.Price * l.Quantity), 2),
                        OrderDetails = lines
                    });
                }
                await db.SaveChangesAsync();
            }
        }

        async Task EnsureUser(string email, string role)
        {
            var user = await users.FindByEmailAsync(email);
            if (user == null)
            {
                user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
                EnsureSuccess(await users.CreateAsync(user, DemoPassword));
            }
            if (!await users.IsInRoleAsync(user, role))
                EnsureSuccess(await users.AddToRoleAsync(user, role));
        }
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
