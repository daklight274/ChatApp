using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.DTOs
{
    public record OnlineUserDto(
        string UserId,
        string DisplayName,
        bool IsOnline
    );
}
