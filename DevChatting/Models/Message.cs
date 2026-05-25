using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace DevChatting.Models
{
    [Table("Messages")]
    public class Message
    {
        public int Id { get; set; }
        public string Text { get; set; } = "";
        public DateTime Timestamp { get; set; }
        public bool IsPinned { get; set; } = false;
        public string? FilePath { get; set; }
        public string? FileName { get; set; }

        // FKs
        public int UserId { get; set; }
        public User? User { get; set; }

        public int GroupId { get; set; }
        public Group? Group { get; set; }

        public int? ReplyToId { get; set; }
        public Message? ReplyTo { get; set; }
    }
}
