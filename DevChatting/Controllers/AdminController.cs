
using DevChatting.Data;
using DevChatting.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Text;

namespace DevChatting.Controllers
{
    public class AdminController : Controller
    {
        private readonly ChatDbContext db;
        public AdminController(ChatDbContext db) => this.db = db;

        private bool IsDevendra()
            => string.Equals(HttpContext.Session.GetString("Username"), "Devendra", StringComparison.OrdinalIgnoreCase);

        public IActionResult Users()
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            var users = db.Users.OrderBy(u => u.Id).ToList();
            ViewBag.UsersWithMessages = db.Messages.Select(m => m.UserId).Distinct().ToList();
            return View(users);
        }

        public IActionResult Groups()
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            return View(db.Groups.Include(g => g.Users).OrderBy(g => g.GroupName).ToList());
        }

        [HttpGet]
        public async Task<IActionResult> PromoteToAdmin(int id)
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            var user = await db.Users.FindAsync(id);
            if (user != null && !string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                user.Role = "Admin";
                await db.SaveChangesAsync();
                TempData["Success"] = "User promoted to Admin.";
            }

            return RedirectToAction("Users");
        }

        [HttpGet]
        public async Task<IActionResult> DemoteToUser(int id)
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            var user = await db.Users.FindAsync(id);
            if (user == null)
            {
                TempData["Error"] = "User not found.";
                return RedirectToAction("Users");
            }

            if (string.Equals(user.Username, "Devendra", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Main user Devendra cannot be demoted.";
                return RedirectToAction("Users");
            }

            user.Role = "User";
            await db.SaveChangesAsync();
            TempData["Success"] = "User changed to normal user role.";
            return RedirectToAction("Users");
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(int id)
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            var user = await db.Users.FindAsync(id);
            if (user == null)
            {
                TempData["Error"] = "User not found.";
                return RedirectToAction("Users");
            }

            if (string.Equals(user.Username, "Devendra", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Cannot reset Devendra password from this action.";
                return RedirectToAction("Users");
            }

            const string tempPassword = "Welcome@123";
            using var hmac = new System.Security.Cryptography.HMACSHA512();
            user.PasswordSalt = hmac.Key;
            user.PasswordHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(tempPassword));
            await db.SaveChangesAsync();

            TempData["Success"] = $"Password reset for {user.Username}. Temporary password: {tempPassword}";
            return RedirectToAction("Users");
        }

        [HttpGet]
        public IActionResult CreateGroup()
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> CreateGroup(string groupName)
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            if (string.IsNullOrWhiteSpace(groupName))
            {
                ModelState.AddModelError("", "Group name is required.");
                return View();
            }

            if (db.Groups.Any(g => g.GroupName.ToLower() == groupName.ToLower()))
            {
                ModelState.AddModelError("", "Group already exists.");
                return View();
            }

            var currentUser = await db.Users.FirstOrDefaultAsync(u => u.Username == HttpContext.Session.GetString("Username"));
            var group = new Group { GroupName = groupName, Users = new List<User>() };
            if (currentUser != null)
                group.Users.Add(currentUser);

            db.Groups.Add(group);
            await db.SaveChangesAsync();
            TempData["Success"] = "Group created.";
            return RedirectToAction("Groups");
        }

        [HttpGet]
        public IActionResult CreateUser()
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> CreateUser(string username, string password, string role)
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                ModelState.AddModelError("", "Username and password are required.");
                return View();
            }

            if (db.Users.Any(u => u.Username.ToLower() == username.ToLower()))
            {
                ModelState.AddModelError("", "Username already exists.");
                return View();
            }

            var finalRole = string.Equals(username, "Devendra", StringComparison.OrdinalIgnoreCase) ? "Admin" : role;

            using var hmac = new System.Security.Cryptography.HMACSHA512();
            var user = new User
            {
                Username = username,
                Role = finalRole,
                PasswordSalt = hmac.Key,
                PasswordHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password))
            };

            db.Users.Add(user);
            await db.SaveChangesAsync();
            TempData["Success"] = "User created.";
            return RedirectToAction("Users");
        }

        [HttpGet]
        public IActionResult Delete(int id, string type)
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            if (type == "user")
            {
                var user = db.Users.Include(u => u.Groups).FirstOrDefault(u => u.Id == id);
                if (user == null)
                {
                    TempData["Error"] = "User not found.";
                    return RedirectToAction("Users");
                }

                ViewBag.Type = "user";
                ViewBag.Name = user.Username;
                ViewBag.Id = user.Id;
                return View("Delete");
            }
            else if (type == "group")
            {
                var group = db.Groups.Include(g => g.Users).FirstOrDefault(g => g.Id == id);
                if (group == null)
                {
                    TempData["Error"] = "Group not found.";
                    return RedirectToAction("Groups");
                }

                ViewBag.Type = "group";
                ViewBag.Name = group.GroupName;
                ViewBag.Id = group.Id;
                return View("Delete");
            }

            TempData["Error"] = "Invalid delete type.";
            return RedirectToAction("Users");
        }

        [HttpPost]
        public async Task<IActionResult> DeleteConfirmed(int id, string type)
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            if (type == "user")
            {
                var user = db.Users.Include(u => u.Groups).FirstOrDefault(u => u.Id == id);
                if (user == null)
                {
                    TempData["Error"] = "User not found.";
                    return RedirectToAction("Users");
                }

                if (string.Equals(user.Username, "Devendra", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["Error"] = "Main user Devendra cannot be deleted.";
                    return RedirectToAction("Users");
                }

                db.Messages.RemoveRange(db.Messages.Where(m => m.UserId == id));
                db.StarredMessages.RemoveRange(db.StarredMessages.Where(s => s.UserId == id));
                user.Groups?.Clear();
                db.Users.Remove(user);
                await db.SaveChangesAsync();

                TempData["Success"] = $"User '{user.Username}' fully deleted.";
                return RedirectToAction("Users");
            }
            else if (type == "group")
            {
                var group = db.Groups.Include(g => g.Users).FirstOrDefault(g => g.Id == id);
                if (group == null)
                {
                    TempData["Error"] = "Group not found.";
                    return RedirectToAction("Groups");
                }

                group.Users?.Clear();
                db.Messages.RemoveRange(db.Messages.Where(m => m.GroupId == id));
                db.Groups.Remove(group);
                await db.SaveChangesAsync();
                TempData["Success"] = "Group deleted.";
                return RedirectToAction("Groups");
            }

            TempData["Error"] = "Invalid delete type.";
            return RedirectToAction("Users");
        }

        [HttpGet]
        public IActionResult AssignUsersToGroup()
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            ViewBag.Users = db.Users.OrderBy(u => u.Username).ToList();
            ViewBag.Groups = db.Groups.OrderBy(g => g.GroupName).ToList();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> AssignUsersToGroup(int groupId, List<int> userIds)
        {
            if (!IsDevendra())
                return RedirectToAction("Index", "Chat");

            var group = db.Groups.Include(g => g.Users).FirstOrDefault(g => g.Id == groupId);
            if (group == null)
            {
                TempData["Error"] = "Group not found.";
                return RedirectToAction("Groups");
            }

            userIds ??= new List<int>();

            foreach (var userId in userIds.Distinct())
            {
                var user = db.Users.Find(userId);
                if (user != null && !group.Users!.Any(u => u.Id == user.Id))
                {
                    group.Users.Add(user);
                }
            }

            var devendra = db.Users.FirstOrDefault(u => u.Username == "Devendra");
            if (devendra != null && !group.Users!.Any(u => u.Id == devendra.Id))
            {
                group.Users.Add(devendra);
            }

            await db.SaveChangesAsync();
            TempData["Success"] = "Users added to group without removing existing members.";
            return RedirectToAction("Groups");
        }
    }
}
