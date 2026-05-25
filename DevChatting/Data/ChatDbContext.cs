using DevChatting.Models;
using Microsoft.EntityFrameworkCore;

namespace DevChatting.Data
{
    public class ChatDbContext : DbContext
    {
        public ChatDbContext(DbContextOptions<ChatDbContext> options) : base(options) { }

        public DbSet<User> Users { get; set; } = null!;
        public DbSet<Group> Groups { get; set; } = null!;
        public DbSet<Message> Messages { get; set; } = null!;
        public DbSet<StarredMessage> StarredMessages { get; set; } = null!;
        public DbSet<UserNote> UserNotes { get; set; } = null!; // <-- new

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<User>()
                .HasMany(u => u.Groups)
                .WithMany(g => g.Users);

            modelBuilder.Entity<Message>()
                .HasOne(m => m.User)
                .WithMany(u => u.Messages)
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Message>()
                .HasOne(m => m.Group)
                .WithMany(g => g.Messages)
                .HasForeignKey(m => m.GroupId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Message>()
                .HasOne(m => m.ReplyTo)
                .WithMany()
                .HasForeignKey(m => m.ReplyToId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StarredMessage>()
                .HasIndex(s => new { s.UserId, s.MessageId })
                .IsUnique();

            modelBuilder.Entity<UserNote>()
                .HasIndex(n => new { n.UserId, n.GroupId })
                .IsUnique();

            base.OnModelCreating(modelBuilder);
        }
    }
}
