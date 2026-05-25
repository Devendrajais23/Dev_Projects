using System.ComponentModel.DataAnnotations.Schema;

namespace DevChatting.Models
{
    [Table("UserNotes")]
    public class UserNote
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public User? User { get; set; }

        public int GroupId { get; set; }
        public Group? Group { get; set; }

        public string Note { get; set; } = "";
    }
}
