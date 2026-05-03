using ChatApp.Application.DTOs;
using ChatApp.Application.Interfaces;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.Services
{
    public class OnlineService : IOnlineService
    {
        private readonly IDatabase _cache;

        // TTL 35 giây — client phải heartbeat mỗi 30 giây để giữ online
        private static readonly TimeSpan OnlineTtl = TimeSpan.FromSeconds(35);

        public OnlineService(IConnectionMultiplexer redis)
        {
            _cache = redis.GetDatabase();
        }

        public async Task SetOnlineAsync(string userId, string displayName)
        {
            // Lưu 2 key:
            // "online:{userId}" → "displayName" (TTL 35s)
            await _cache.StringSetAsync(
                OnlineKey(userId),
                displayName,
                OnlineTtl);
        }

        public async Task SetOfflineAsync(string userId)
        {
            await _cache.KeyDeleteAsync(OnlineKey(userId));
        }

        public async Task<bool> IsOnlineAsync(string userId)
        {
            return await _cache.KeyExistsAsync(OnlineKey(userId));
        }

        public async Task<List<OnlineUserDto>> GetOnlineUsersInRoomAsync(
            List<string> userIds)
        {
            if (!userIds.Any())
                return new List<OnlineUserDto>();

            // Batch check tất cả user trong phòng cùng lúc
            var tasks = userIds.Select(async userId =>
            {
                var displayName = await _cache.StringGetAsync(OnlineKey(userId));
                return new OnlineUserDto(
                    userId,
                    displayName.HasValue ? displayName.ToString() : "Unknown",
                    displayName.HasValue);
            });

            var results = await Task.WhenAll(tasks);
            return results.ToList();
        }

        private static string OnlineKey(string userId) => $"online:{userId}";
    }
}
