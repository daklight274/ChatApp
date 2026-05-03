using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.DTOs
{
    public record RoomDto(
        string Id,
        string Name,
        string? Description,
        bool IsPrivate,
        int MemberCount,
        DateTime CreatedAt
    );
}
