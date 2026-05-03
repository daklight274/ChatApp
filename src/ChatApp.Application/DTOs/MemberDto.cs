using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.DTOs
{
    public record MemberDto(
        string UserId,
        string DisplayName,
        string Role,
        DateTime JoinedAt
    );
}
