using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Domain.Entities
{
    public class Message
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Content { get; set; } = string.Empty;
        public DateTime SentAt { get; set; } = DateTime.UtcNow;
        public bool IsDeleted { get; set; } = false;

        // FK
        public string UserId { get; set; } = string.Empty;
        public User User { get; set; } = null!;

        public string RoomId { get; set; }
        public Room Room { get; set; } = null!;
    }
}
