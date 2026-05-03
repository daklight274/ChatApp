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
    public class MessageService : IMessageService
    {
        private readonly AppDbContext _db;

        public MessageService(AppDbContext db) => _db = db;

        public async Task<MessageDto> SaveMessageAsync(
            string roomId, string userId, string content)
        {
            // Kiểm tra user có trong phòng không
            var isMember = await _db.RoomMembers
                .AnyAsync(m => m.RoomId == roomId && m.UserId == userId);

            if (!isMember)
                throw new UnauthorizedAccessException(
                    "Bạn không phải thành viên của phòng này.");

            var message = new Message
            {
                RoomId = roomId,
                UserId = userId,
                Content = content
            };

            _db.Messages.Add(message);
            await _db.SaveChangesAsync();

            // Load lại để có DisplayName
            var saved = await _db.Messages
                .Include(m => m.User)
                .FirstAsync(m => m.Id == message.Id);

            return ToDto(saved);
        }

        public async Task<PagedMessagesDto> GetHistoryAsync(
            string roomId, string userId,
            DateTime? before, int take = 20)
        {
            // Kiểm tra user có trong phòng không
            var isMember = await _db.RoomMembers
                .AnyAsync(m => m.RoomId == roomId && m.UserId == userId);

            if (!isMember)
                throw new UnauthorizedAccessException(
                    "Bạn không phải thành viên của phòng này.");

            var query = _db.Messages
                .Include(m => m.User)
                .Where(m => m.RoomId == roomId && !m.IsDeleted);

            // Cursor pagination — lấy tin nhắn trước thời điểm "before"
            if (before.HasValue)
                query = query.Where(m => m.SentAt < before.Value);

            var messages = await query
                .OrderByDescending(m => m.SentAt)
                .Take(take + 1) // lấy thêm 1 để biết còn tin nhắn cũ hơn không
                .ToListAsync();

            var hasMore = messages.Count > take;
            if (hasMore) messages = messages.Take(take).ToList();

            // Trả về theo thứ tự cũ → mới
            messages.Reverse();

            return new PagedMessagesDto(
                messages.Select(ToDto).ToList(),
                hasMore,
                hasMore ? messages.First().SentAt : null);
        }

        public async Task MarkAsReadAsync(string roomId, string userId)
        {
            var member = await _db.RoomMembers
                .FirstOrDefaultAsync(m => m.RoomId == roomId && m.UserId == userId);

            if (member == null) return;

            member.LastReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        public async Task<bool> DeleteMessageAsync(string messageId, string userId)
        {
            var message = await _db.Messages
                .FirstOrDefaultAsync(m => m.Id == messageId && m.UserId == userId);

            if (message == null) return false;

            // Soft delete — không xóa thật, chỉ đánh dấu
            message.IsDeleted = true;
            message.Content = "Tin nhắn đã bị xóa.";

            await _db.SaveChangesAsync();
            return true;
        }

        private static MessageDto ToDto(Message m) => new(
            m.Id,
            m.Content,
            m.UserId,
            m.User.DisplayName,
            m.RoomId,
            m.SentAt);
    }
}
