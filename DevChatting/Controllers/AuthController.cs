
using DevChatting.Data;
using DevChatting.Models;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using System;

namespace DevChatting.Controllers
{
    public class AuthController : Controller
    {
        private readonly ChatDbContext db;
        public AuthController(ChatDbContext context) => db = context;

        [HttpGet] public IActionResult Login() => View();

        [HttpPost]
        public IActionResult Login(string username, string password)
        {
            TempData.Clear();

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                TempData["Error"] = "Username and password are required.";
                return View();
            }

            var user = db.Users.FirstOrDefault(u => u.Username == username);
            
            // Auto-create user if doesn't exist (for easy testing)
            if (user == null)
            {
                using var hmac = new HMACSHA512();
                user = new User
                {
                    Username = username,
                    PasswordSalt = hmac.Key,
                    PasswordHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password)),
                    Role = string.Equals(username, "Devendra", StringComparison.OrdinalIgnoreCase) ? "Admin" : "User"
                };
                db.Users.Add(user);
                db.SaveChanges();
            }
            else
            {
                // Verify password for existing users
                if (user.PasswordSalt == null || user.PasswordHash == null)
                {
                    TempData["Error"] = "Invalid credentials.";
                    return View();
                }

                using var hmac = new HMACSHA512(user.PasswordSalt);
                var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password));

                if (!hash.SequenceEqual(user.PasswordHash))
                {
                    TempData["Error"] = "Invalid credentials.";
                    return View();
                }
            }

            var role = string.Equals(user.Username, "Devendra", StringComparison.OrdinalIgnoreCase) ? "Admin" : (user.Role ?? "User");
            if (string.Equals(user.Username, "Devendra", StringComparison.OrdinalIgnoreCase) && user.Role != "Admin")
            {
                user.Role = "Admin";
                db.SaveChanges();
            }

            HttpContext.Session.SetString("Username", user.Username);
            HttpContext.Session.SetString("Role", role);

            return RedirectToAction("Index", "Chat");
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            TempData.Clear();
            return RedirectToAction("Login", "Auth");
        }

        [HttpGet] public IActionResult Register() => View();

        [HttpPost]
        public IActionResult Register(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Username and password required.";
                return View();
            }

            if (db.Users.Any(u => u.Username!.ToLower() == username.ToLower()))
            {
                ViewBag.Error = "User already exists.";
                return View();
            }

            using var hmac = new HMACSHA512();
            db.Users.Add(new User
            {
                Username = username,
                PasswordSalt = hmac.Key,
                PasswordHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password)),
                Role = "User"
            });
            db.SaveChanges();
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult CreateAdminUser()
        {
            if (db.Users.Any(u => u.Username == "Devendra"))
                return Content("Exists");

            using var hmac = new HMACSHA512();
            db.Users.Add(new User
            {
                Username = "Devendra",
                PasswordSalt = hmac.Key,
                PasswordHash = hmac.ComputeHash(Encoding.UTF8.GetBytes("Dev@4522")),
                Role = "Admin"
            });
            db.SaveChanges();
            return Content("Admin created");
        }
    }
}
