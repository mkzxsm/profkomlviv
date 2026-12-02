using BCrypt.Net;
using ProfkomBackend.Models;

namespace ProfkomBackend.Data
{
    public static class DbInitializer
    {
        /// <summary>
        /// Створює першого адміністратора, якщо таблиця Admins порожня.
        /// Облікові дані беруться лише з конфігурації (змінні середовища
        /// Seed__AdminUsername / Seed__AdminPassword або user-secrets), ніколи з коду.
        /// Після першого входу пароль слід змінити.
        /// </summary>
        public static void Seed(AppDbContext db, IConfiguration config)
        {
            if (db.Admins.Any()) return;

            var username = config["Seed:AdminUsername"]?.Trim();
            var password = config["Seed:AdminPassword"]?.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                Console.WriteLine("Admins table is empty and Seed:AdminUsername / Seed:AdminPassword are not set; no admin was created.");
                return;
            }

            db.Admins.Add(new Admin
            {
                Username = username,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                Role = "admin"
            });
            db.SaveChanges();
        }
    }
}
