using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // A message sent from About & Contact. It goes to the System Administrator
    // (account and system topics) or HR (leave topics), who see it in their
    // Notifications and can reply there.
    public class ContactMessage
    {
        public int Id { get; set; }

        // The sender's account, if they have one (matched by being logged in or by email).
        public string? SenderUserId { get; set; }              // FK → AspNetUsers
        public ApplicationUser? SenderUser { get; set; }

        [Required, StringLength(100)]
        public string SenderName { get; set; } = string.Empty;

        [Required, StringLength(256)]
        public string SenderEmail { get; set; } = string.Empty;

        [Required, StringLength(20)]
        public string Topic { get; set; } = "other";           // account, leave, bug, other

        [Required, StringLength(20)]
        public string SentToRole { get; set; } = "Admin";      // Admin or HR

        [Required, StringLength(1000)]
        public string Body { get; set; } = string.Empty;

        public DateTime SentAt { get; set; } = DateTime.Now;

        public ICollection<ContactReply> Replies { get; set; } = new List<ContactReply>();
    }

    // A reply from the System Administrator or HR. The sender sees it in their Notifications.
    public class ContactReply
    {
        public int Id { get; set; }

        public int ContactMessageId { get; set; }              // FK → ContactMessages
        public ContactMessage? ContactMessage { get; set; }

        public string? RepliedById { get; set; }               // FK → AspNetUsers
        public ApplicationUser? RepliedBy { get; set; }

        [Required, StringLength(1000)]
        public string Body { get; set; } = string.Empty;

        public DateTime RepliedAt { get; set; } = DateTime.Now;
    }
}
