using ChatApp.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.Interfaces
{
    public interface IRoomService
    {
        Task<List<RoomDto>> GetAllAsync();
        Task<List<RoomDto>> GetMyRoomsAsync(string userId);
        Task<RoomDto> CreateAsync(string name, string? description, bool isPrivate, string userId);
        Task<bool> JoinAsync(string roomId, string userId);
        Task<bool> LeaveAsync(string roomId, string userId);
        Task<List<MemberDto>> GetMembersAsync(string roomId);
    }
}
