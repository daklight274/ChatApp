using ChatApp.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.Interfaces
{
    public interface IOnlineService
    {
        Task SetOnlineAsync(string userId, string displayName);
        Task SetOfflineAsync(string userId);
        Task<bool> IsOnlineAsync(string userId);
        Task<List<OnlineUserDto>> GetOnlineUsersInRoomAsync(List<string> userIds);
    }
}
