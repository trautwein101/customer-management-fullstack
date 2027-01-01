using CustomerManagement.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CustomerManagement.Api.Data
{
    public static class DatabaseSeeder
    {
        public static async Task SeedAsync(
            ApplicationDbContext context,
            IConfiguration configuration)
        {
            var username = configuration["DemoAuth:Username"];
            var password = configuration["DemoAuth:Password"];

            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "Development user credentials are not configured.");
            }

            username = username.Trim().ToLowerInvariant();

            var userExists = await context.Users
                .AnyAsync(u => u.Username == username);

            if (userExists)
                return;

            var user = new User
            {
                Username = username,
                Role = "Admin",
                IsActive = true
            };

            var passwordHasher = new PasswordHasher<User>();

            user.PasswordHash = passwordHasher.HashPassword(
                user,
                password);

            context.Users.Add(user);

            await context.SaveChangesAsync();
        }
    }
}