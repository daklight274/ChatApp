using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.DTOs
{
    public record MessageDto(
        string Id,
        string Content,
        string UserId,
        string DisplayName,
        string RoomId,
        DateTime SentAt
    );

    public record PagedMessagesDto(
        List<MessageDto> Messages,
        bool HasMore,
        DateTime? NextCursor
    );
}
