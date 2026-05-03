using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Domain.Entities
{
    public class RoomMember
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastReadAt { get; set; }
        public RoomMemberRole Role { get; set; } = RoomMemberRole.Member;

        // FK
        public string UserId { get; set; } = string.Empty;
        public User User { get; set; } = null!;

        public string RoomId { get; set; }
        public Room Room { get; set; } = null!;
    }

    public enum RoomMemberRole
    {
        Member,
        Admin
    }
}
