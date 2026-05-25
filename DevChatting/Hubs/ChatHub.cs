
using DevChatting.Data;
using DevChatting.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;

namespace DevChatting.Hubs
{
    public class ChatHub : Hub
    {
        private readonly ChatDbContext _context;

        private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, int>> GroupUsers = new();
        private static readonly ConcurrentDictionary<string, (string Username, string Group)> ConnectionMap = new();
        private static readonly ConcurrentDictionary<int, ConcurrentDictionary<string, byte>> SeenByUsers = new();

        public ChatHub(ChatDbContext context)
        {
            _context = context;
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (ConnectionMap.TryRemove(Context.ConnectionId, out var info))
            {
                RemoveUserFromGroup(info.Group, info.Username);
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, info.Group);
                await UpdateOnlineUsers(info.Group);
            }

            await base.OnDisconnectedAsync(exception);
        }

        public async Task JoinGroup(string group)
        {
            var username = Context.GetHttpContext()?.Session?.GetString("Username");
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(group))
            {
                return;
            }

            if (ConnectionMap.TryGetValue(Context.ConnectionId, out var existing))
            {
                if (!string.Equals(existing.Group, group, StringComparison.Ordinal))
                {
                    RemoveUserFromGroup(existing.Group, existing.Username);
                    await Groups.RemoveFromGroupAsync(Context.ConnectionId, existing.Group);
                    await UpdateOnlineUsers(existing.Group);
                }
            }

            ConnectionMap[Context.ConnectionId] = (username, group);
            await Groups.AddToGroupAsync(Context.ConnectionId, group);

            var groupUsers = GroupUsers.GetOrAdd(group, _ => new ConcurrentDictionary<string, int>());
            groupUsers.AddOrUpdate(username, 1, (_, count) => count + 1);

            await UpdateOnlineUsers(group);
        }

        private void RemoveUserFromGroup(string group, string username)
        {
            if (!GroupUsers.TryGetValue(group, out var users))
            {
                return;
            }

            users.AddOrUpdate(username, 0, (_, count) => Math.Max(0, count - 1));
            if (users.TryGetValue(username, out var left) && left <= 0)
            {
                users.TryRemove(username, out _);
            }
            if (users.IsEmpty)
            {
                GroupUsers.TryRemove(group, out _);
            }
        }

        private async Task UpdateOnlineUsers(string group)
        {
            var users = GroupUsers.TryGetValue(group, out var set)
                ? set.Where(x => x.Value > 0).Select(x => x.Key).OrderBy(u => u).ToList()
                : new List<string>();

            await Clients.Group(group).SendAsync("UpdateOnlineUsers", users);
        }

        public async Task Typing(string group, string username)
        {
            if (string.IsNullOrWhiteSpace(group) || string.IsNullOrWhiteSpace(username))
            {
                return;
            }

            await Clients.Group(group).SendAsync("UserTyping", username);
        }

        public async Task SendMessage(string text, string groupName, int? replyToId, string? filePath = null, string? fileName = null)
        {
            var username = Context.GetHttpContext()?.Session?.GetString("Username");
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(groupName))
            {
                return;
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            var group = await _context.Groups.FirstOrDefaultAsync(g => g.GroupName == groupName);
            if (user == null || group == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(filePath))
            {
                return;
            }

            string? replyToText = null;
            if (replyToId.HasValue)
            {
                replyToText = await _context.Messages.Where(m => m.Id == replyToId.Value).Select(m => m.Text).FirstOrDefaultAsync();
            }

            var message = new Message
            {
                Text = text?.Trim() ?? string.Empty,
                Timestamp = DateTime.Now,
                UserId = user.Id,
                GroupId = group.Id,
                FilePath = filePath,
                FileName = fileName,
                ReplyToId = replyToId
            };

            _context.Messages.Add(message);
            await _context.SaveChangesAsync();

            await Clients.Group(groupName).SendAsync("ReceiveMessage", new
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
        }

        public async Task DeleteMessage(int messageId)
        {
            var message = await _context.Messages.Include(m => m.Group).Include(m => m.User)
                .FirstOrDefaultAsync(m => m.Id == messageId);
            var sessionUser = Context.GetHttpContext()?.Session?.GetString("Username");

            if (message == null || message.User?.Username != sessionUser)
            {
                return;
            }

            var groupName = message.Group?.GroupName ?? string.Empty;
            _context.Messages.Remove(message);
            await _context.SaveChangesAsync();

            if (!string.IsNullOrWhiteSpace(groupName))
            {
                await Clients.Group(groupName).SendAsync("MessageDeleted", new
                {
                    id = messageId,
                    replacementText = "This message was deleted"
                });
            }
        }

        public async Task EditMessage(int messageId, string newText)
        {
            var message = await _context.Messages.Include(m => m.User).Include(m => m.Group)
                .FirstOrDefaultAsync(m => m.Id == messageId);
            if (message == null || string.IsNullOrWhiteSpace(newText))
            {
                return;
            }

            var sessionUser = Context.GetHttpContext()?.Session?.GetString("Username");
            if (message.User?.Username != sessionUser)
            {
                return;
            }

            message.Text = newText.Trim() + " (edited)";
            await _context.SaveChangesAsync();

            if (!string.IsNullOrWhiteSpace(message.Group?.GroupName))
            {
                await Clients.Group(message.Group.GroupName).SendAsync("MessageEdited", new
                {
                    id = messageId,
                    updatedText = message.Text
                });
            }
        }

        public async Task StarMessage(int messageId)
        {
            var username = Context.GetHttpContext()?.Session?.GetString("Username");
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            var message = await _context.Messages.FindAsync(messageId);

            if (user == null || message == null)
            {
                return;
            }

            var exists = await _context.StarredMessages.AnyAsync(s => s.UserId == user.Id && s.MessageId == message.Id);
            if (exists)
            {
                return;
            }

            _context.StarredMessages.Add(new StarredMessage
            {
                UserId = user.Id,
                MessageId = message.Id
            });
            await _context.SaveChangesAsync();

            await Clients.Caller.SendAsync("StarStateChanged", new { id = messageId, starred = true });
        }

        public async Task UnstarMessage(int messageId)
        {
            var username = Context.GetHttpContext()?.Session?.GetString("Username");
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null)
            {
                return;
            }

            var existing = await _context.StarredMessages
                .FirstOrDefaultAsync(s => s.UserId == user.Id && s.MessageId == messageId);

            if (existing == null)
            {
                return;
            }

            _context.StarredMessages.Remove(existing);
            await _context.SaveChangesAsync();

            await Clients.Caller.SendAsync("StarStateChanged", new { id = messageId, starred = false });
        }

        public async Task MarkAsRead(int messageId, string groupName)
        {
            var username = Context.GetHttpContext()?.Session?.GetString("Username");
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(groupName))
            {
                return;
            }

            var seenSet = SeenByUsers.GetOrAdd(messageId, _ => new ConcurrentDictionary<string, byte>());
            seenSet[username] = 0;

            await Clients.Group(groupName).SendAsync("MessageSeenUpdate", new
            {
                id = messageId,
                seenBy = seenSet.Count
            });
        }

        public async Task PinMessage(int messageId)
        {
            var message = await _context.Messages.Include(m => m.Group).Include(m => m.User).FirstOrDefaultAsync(m => m.Id == messageId);
            if (message == null || string.IsNullOrWhiteSpace(message.Group?.GroupName))
            {
                return;
            }

            message.IsPinned = true;
            await _context.SaveChangesAsync();

            await Clients.Group(message.Group.GroupName).SendAsync("MessagePinned", new
            {
                id = message.Id,
                user = message.User?.Username,
                text = message.Text
            });
        }

        public async Task UnpinMessage(int messageId)
        {
            var message = await _context.Messages.Include(m => m.Group).FirstOrDefaultAsync(m => m.Id == messageId);
            if (message == null || string.IsNullOrWhiteSpace(message.Group?.GroupName))
            {
                return;
            }

            message.IsPinned = false;
            await _context.SaveChangesAsync();

            await Clients.Group(message.Group.GroupName).SendAsync("MessageUnpinned", message.Id);
        }
    }
}
