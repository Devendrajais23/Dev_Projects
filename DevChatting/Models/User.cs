using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace DevChatting.Models
{
    [Table("Users")]
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public byte[] PasswordHash { get; set; } = Array.Empty<byte>();
        public byte[] PasswordSalt { get; set; } = Array.Empty<byte>();
        public string? Note { get; set; } // optional personal note (not used directly as UserNote)
        public string Role { get; set; } = "User";

        // Navigation
        public ICollection<Message> Messages { get; set; } = new List<Message>();
        public ICollection<Group> Groups { get; set; } = new List<Group>();
    }
}
