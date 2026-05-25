using System.ComponentModel.DataAnnotations.Schema;

namespace DevChatting.Models
{
    [Table("StarredMessages")]
    public class StarredMessage
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User? User { get; set; }

        public int MessageId { get; set; }
        public Message? Message { get; set; }
    }
}
