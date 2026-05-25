using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace DevChatting.Models
{
    [Table("Groups")]
    public class Group
    {
        public int Id { get; set; }
        public string GroupName { get; set; } = "";
        public ICollection<Message> Messages { get; set; } = new List<Message>();
        public ICollection<User> Users { get; set; } = new List<User>();
    }
}
