using ChatApp.Application.DTOs;
using ChatApp.Application.Interfaces;
using ChatApp.Domain.Entities;
using ChatApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.Services
{
    public class RoomService : IRoomService
    {
        private readonly AppDbContext _db;

        public RoomService(AppDbContext db) => _db = db;

        public async Task<List<RoomDto>> GetAllAsync() =>
            await _db.Rooms
                .Where(r => !r.IsPrivate)
                .Select(r => ToDto(r))
                .ToListAsync();

        public async Task<List<RoomDto>> GetMyRoomsAsync(string userId) =>
            await _db.Rooms
                .Where(r => r.Members.Any(m => m.UserId == userId))
                .Select(r => ToDto(r))
                .ToListAsync();

        public async Task<RoomDto> CreateAsync(
            string name, string? description, bool isPrivate, string userId)
        {
            var room = new Room
            {
                Name = name,
                Description = description,
                IsPrivate = isPrivate,
                CreatedByUserId = userId
            };

            _db.Rooms.Add(room);

            // Người tạo phòng tự động là Admin
            _db.RoomMembers.Add(new RoomMember
            {
                RoomId = room.Id,
                UserId = userId,
                Role = RoomMemberRole.Admin
            });

            await _db.SaveChangesAsync();

            return await _db.Rooms
                .Where(r => r.Id == room.Id)
                .Select(r => ToDto(r))
                .FirstAsync();
        }

        public async Task<bool> JoinAsync(string roomId, string userId)
        {
            var room = await _db.Rooms.FindAsync(roomId);
            if (room == null) return false;

            // Kiểm tra đã join chưa
            var alreadyMember = await _db.RoomMembers
                .AnyAsync(m => m.RoomId == roomId && m.UserId == userId);

            if (alreadyMember) return false;

            _db.RoomMembers.Add(new RoomMember
            {
                RoomId = roomId,
                UserId = userId,
                Role = RoomMemberRole.Member
            });

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> LeaveAsync(string roomId, string userId)
        {
            var member = await _db.RoomMembers
                .FirstOrDefaultAsync(m => m.RoomId == roomId && m.UserId == userId);

            if (member == null) return false;

            _db.RoomMembers.Remove(member);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<List<MemberDto>> GetMembersAsync(string roomId) =>
            await _db.RoomMembers
                .Include(m => m.User)
                .Where(m => m.RoomId == roomId)
                .Select(m => new MemberDto(
                    m.UserId,
                    m.User.DisplayName,
                    m.Role.ToString(),
                    m.JoinedAt))
                .ToListAsync();

        private static RoomDto ToDto(Room r) => new(
            r.Id, r.Name, r.Description, r.IsPrivate,
            r.Members.Count, r.CreatedAt);
    }
}
