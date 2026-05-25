
using DevChatting.Data;
using DevChatting.Hubs;
using DevChatting.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DevChatting.Controllers
{
    public class ChatController : Controller
    {
        private readonly ChatDbContext db;
        private readonly IHubContext<ChatHub> hub;

        public ChatController(ChatDbContext db, IHubContext<ChatHub> hub)
        {
            this.db = db;
            this.hub = hub;
        }

        public IActionResult Index()
        {
            var username = HttpContext.Session.GetString("Username");
            if (string.IsNullOrWhiteSpace(username))
            {
                TempData.Remove("Error");
                return RedirectToAction("Login", "Auth");
            }

            var user = db.Users.Include(u => u.Groups).FirstOrDefault(u => u.Username == username);

            var isDevendra = string.Equals(username, "Devendra", StringComparison.OrdinalIgnoreCase);
            var assignedGroupIds = isDevendra
                ? db.Groups.Select(g => g.Id).ToList()
                : (user?.Groups.Select(g => g.Id).ToList() ?? new List<int>());
            ViewBag.UserGroups = isDevendra
                ? db.Groups.Select(g => g.GroupName).OrderBy(n => n).ToList()
                : (user?.Groups.Select(g => g.GroupName).ToList() ?? new List<string>());
            ViewBag.AssignedGroupIds = assignedGroupIds;
            ViewBag.Username = username;
            return View(db.Groups.OrderBy(g => g.GroupName).ToList());
        }

        public IActionResult JoinGroup(int id)
        {
            var username = HttpContext.Session.GetString("Username");
            if (string.IsNullOrWhiteSpace(username))
            {
                return RedirectToAction("Login", "Auth");
            }

            var user = db.Users.Include(u => u.Groups).FirstOrDefault(u => u.Username == username);
            var group = db.Groups.Include(g => g.Users).FirstOrDefault(g => g.Id == id);

            if (user == null || group == null)
            {
                TempData["Error"] = "Group or user not found.";
                return RedirectToAction("Index");
            }

            var isDevendra = string.Equals(username, "Devendra", StringComparison.OrdinalIgnoreCase);
            if (!isDevendra && !group.Users.Any(u => u.Id == user.Id))
            {
                TempData["Error"] = "You are not assigned to this group.";
                return RedirectToAction("Index");
            }

            return BuildChatView(user, group);
        }

        public IActionResult Group(string groupName)
        {
            var username = HttpContext.Session.GetString("Username");
            if (string.IsNullOrWhiteSpace(username))
            {
                return RedirectToAction("Login", "Auth");
            }

            var user = db.Users.Include(u => u.Groups).FirstOrDefault(u => u.Username == username);
            var group = db.Groups.Include(g => g.Users).FirstOrDefault(g => g.GroupName == groupName);

            var isDevendra = string.Equals(username, "Devendra", StringComparison.OrdinalIgnoreCase);
            if (user == null || group == null || (!isDevendra && !group.Users.Any(u => u.Id == user.Id)))
            {
                TempData["Error"] = "You are not a member of this group.";
                return RedirectToAction("Index");
            }

            return BuildChatView(user, group);
        }

        private IActionResult BuildChatView(User user, Group group)
        {
            TempData.Remove("Error");

            var messages = db.Messages
                .Where(m => m.GroupId == group.Id)
                .Include(m => m.User)
                .Include(m => m.ReplyTo)
                .ThenInclude(r => r!.User)
                .OrderBy(m => m.Timestamp)
                .ToList();

            var savedNote = db.UserNotes
                .Where(n => n.UserId == user.Id && n.GroupId == group.Id)
                .Select(n => n.Note)
                .FirstOrDefault() ?? string.Empty;
            var starredMessageIds = db.StarredMessages
                .Where(s => s.UserId == user.Id)
                .Include(s => s.Message)
                .Where(s => s.Message != null && s.Message.GroupId == group.Id)
                .Select(s => s.MessageId)
                .ToList();

            ViewBag.Username = user.Username;
            ViewBag.GroupName = group.GroupName;
            ViewBag.MemberCount = group.Users.Count;
            ViewBag.GroupId = group.Id;
            ViewBag.SavedNote = savedNote;
            ViewBag.StarredMessageIds = starredMessageIds;
            var isDevendra = string.Equals(user.Username, "Devendra", StringComparison.OrdinalIgnoreCase);
            ViewBag.UserGroups = isDevendra
                ? db.Groups.Select(g => g.GroupName).OrderBy(n => n).ToList()
                : user.Groups.Select(g => g.GroupName).OrderBy(g => g).ToList();

            return View("Chat", messages);
        }

                [HttpPost]
        public async Task<IActionResult> SendMessage(string groupName, string text, IFormFile? uploadFile, int? replyToId)
        {
            var username = HttpContext.Session.GetString("Username");
            if (string.IsNullOrWhiteSpace(username))
            {
                return Unauthorized();
            }

            var user = db.Users.Include(u => u.Groups).FirstOrDefault(u => u.Username == username);
            var group = db.Groups.FirstOrDefault(g => g.GroupName == groupName);
            if (user == null || group == null)
            {
                return NotFound();
            }

            var isDevendra = string.Equals(username, "Devendra", StringComparison.OrdinalIgnoreCase);
            if (!isDevendra && !user.Groups.Any(g => g.Id == group.Id))
            {
                return Forbid();
            }

            if (string.IsNullOrWhiteSpace(text) && (uploadFile == null || uploadFile.Length == 0))
            {
                return BadRequest("Message cannot be empty.");
            }

            string? replyToText = null;
            if (replyToId.HasValue)
            {
                var reply = db.Messages.FirstOrDefault(m => m.Id == replyToId.Value && m.GroupId == group.Id);
                if (reply == null)
                {
                    replyToId = null;
                }
                else
                {
                    replyToText = reply.Text;
                }
            }

            var message = new Message
            {
                Text = text?.Trim() ?? string.Empty,
                Timestamp = DateTime.Now,
                UserId = user.Id,
                GroupId = group.Id,
                ReplyToId = replyToId
            };

            if (uploadFile != null && uploadFile.Length > 0)
            {
                var uploadsDir = Path.Combine("wwwroot", "uploads");
                Directory.CreateDirectory(uploadsDir);

                var ext = Path.GetExtension(uploadFile.FileName);
                var safeFileName = $"{Guid.NewGuid()}{ext}";
                var filePath = Path.Combine(uploadsDir, safeFileName);

                await using var stream = new FileStream(filePath, FileMode.Create);
                await uploadFile.CopyToAsync(stream);

                message.FileName = uploadFile.FileName;
                message.FilePath = "/uploads/" + safeFileName;
            }

            db.Messages.Add(message);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return BadRequest("Unable to send message. Reply target may be invalid.");
            }

            await hub.Clients.Group(group.GroupName).SendAsync("ReceiveMessage", new
            {
                id = message.Id,
                user = user.Username,
                text = message.Text,
                timestamp = message.Timestamp.ToString("g"),
                filePath = message.FilePath,
                fileName = message.FileName,
                replyToText = replyToText,
                isPinned = message.IsPinned
            });

            return Ok(new { success = true, messageId = message.Id });
        }

        public IActionResult Starred()
        {
            var username = HttpContext.Session.GetString("Username");
            if (string.IsNullOrWhiteSpace(username))
            {
                return RedirectToAction("Login", "Auth");
            }
            var user = db.Users.FirstOrDefault(u => u.Username == username);
            if (user == null)
            {
                return NotFound();
            }

            var starredMessages = db.StarredMessages
                .Include(s => s.Message)
                .ThenInclude(m => m!.User)
                .Include(s => s.Message)
                .ThenInclude(m => m!.Group)
                .Where(s => s.UserId == user.Id && s.Message != null)
                .Select(s => s.Message!)
                .OrderByDescending(m => m.Timestamp)
                .ToList();

            ViewBag.Username = username;
            return View(starredMessages);
        }

        [HttpGet]
        public IActionResult GetNote(string groupName)
        {
            var username = HttpContext.Session.GetString("Username");
            if (string.IsNullOrWhiteSpace(username))
            {
                return Unauthorized();
            }

            var user = db.Users.FirstOrDefault(u => u.Username == username);
            var group = db.Groups.FirstOrDefault(g => g.GroupName == groupName);
            if (user == null || group == null)
            {
                return NotFound();
            }

            var note = db.UserNotes
                .Where(n => n.UserId == user.Id && n.GroupId == group.Id)
                .Select(n => n.Note)
                .FirstOrDefault() ?? string.Empty;

            return Json(new { note });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveNote([FromBody] NoteDto model)
        {
            var username = HttpContext.Session.GetString("Username");
            if (string.IsNullOrWhiteSpace(username))
            {
                return Unauthorized();
            }
            var user = db.Users.FirstOrDefault(u => u.Username == username);
            var group = db.Groups.FirstOrDefault(g => g.GroupName == model.GroupName);
            if (user == null || group == null)
            {
                return NotFound();
            }

            var existing = db.UserNotes.FirstOrDefault(n => n.UserId == user.Id && n.GroupId == group.Id);
            if (existing == null)
            {
                db.UserNotes.Add(new UserNote
                {
                    UserId = user.Id,
                    GroupId = group.Id,
                    Note = model.Note ?? string.Empty
                });
            }
            else
            {
                existing.Note = model.Note ?? string.Empty;
            }

            await db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> PinMessage(int messageId)
        {
            var msg = db.Messages.Include(m => m.Group).Include(m => m.User).FirstOrDefault(m => m.Id == messageId);
            if (msg == null || msg.Group == null || string.IsNullOrWhiteSpace(msg.Group.GroupName))
            {
                return NotFound();
            }

            msg.IsPinned = true;
            await db.SaveChangesAsync();

            await hub.Clients.Group(msg.Group.GroupName).SendAsync("MessagePinned", new
            {
                id = msg.Id,
                user = msg.User?.Username,
                text = msg.Text
            });

            return Ok(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> UnpinMessage(int messageId)
        {
            var msg = db.Messages.Include(m => m.Group).FirstOrDefault(m => m.Id == messageId);
            if (msg == null || msg.Group == null || string.IsNullOrWhiteSpace(msg.Group.GroupName))
            {
                return NotFound();
            }
            msg.IsPinned = false;
            await db.SaveChangesAsync();

            await hub.Clients.Group(msg.Group.GroupName).SendAsync("MessageUnpinned", msg.Id);

            return Ok(new { success = true });
        }
    }
}
