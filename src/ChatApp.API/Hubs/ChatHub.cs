using ChatApp.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace ChatApp.API.Hubs
{
    [Authorize]
    public class ChatHub : Hub
    {
        private readonly IMessageService _messageService;
        private readonly IRoomService _roomService;
        private readonly IOnlineService _onlineService; // ← thêm
        private readonly ILogger<ChatHub> _logger;

        public ChatHub(
            IMessageService messageService,
            IRoomService roomService,
            IOnlineService onlineService, // ← thêm
            ILogger<ChatHub> logger)
        {
            _messageService = messageService;
            _roomService = roomService;
            _onlineService = onlineService; // ← thêm
            _logger = logger;
        }

        // ─── Lifecycle ───────────────────────────────────────────────

        public override async Task OnConnectedAsync()
        {
            var userId = GetUserId();
            var displayName = GetDisplayName();

            // ← thêm: đánh dấu online trong Redis
            await _onlineService.SetOnlineAsync(userId, displayName);

            _logger.LogInformation(
                "CONNECTED — UserId: {UserId}, DisplayName: {Name}, ConnectionId: {ConnId}",
                userId, displayName, Context.ConnectionId);

            // Tự động join lại tất cả phòng của user
            var rooms = await _roomService.GetMyRoomsAsync(userId);
            foreach (var room in rooms)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, room.Id.ToString());

                // ← thêm: thông báo online cho từng phòng
                await Clients.Group(room.Id.ToString()).SendAsync("UserOnline", new
                {
                    userId,
                    displayName,
                    roomId = room.Id
                });
            }

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = GetUserId();
            var displayName = GetDisplayName();

            // ← thêm: đánh dấu offline trong Redis
            await _onlineService.SetOfflineAsync(userId);

            _logger.LogInformation(
                "DISCONNECTED — UserId: {UserId}, ConnectionId: {ConnId}",
                userId, Context.ConnectionId);

            // ← thêm: thông báo offline cho tất cả phòng
            var rooms = await _roomService.GetMyRoomsAsync(userId);
            foreach (var room in rooms)
            {
                await Clients.Group(room.Id.ToString()).SendAsync("UserOffline", new
                {
                    userId,
                    displayName,
                    roomId = room.Id
                });
            }

            await base.OnDisconnectedAsync(exception);
        }

        // ─── Methods ─────────────────────────────────────────────────

        public async Task JoinRoom(string roomId)
        {
            var userId = GetUserId();
            await Groups.AddToGroupAsync(Context.ConnectionId, roomId);

            _logger.LogInformation(
                "JOIN ROOM — UserId: {UserId}, RoomId: {RoomId}",
                userId, roomId);

            await Clients.Group(roomId).SendAsync("UserJoined", new
            {
                userId,
                displayName = GetDisplayName(),
                roomId,
                joinedAt = DateTime.UtcNow
            });
        }

        public async Task LeaveRoom(string roomId)
        {
            var userId = GetUserId();
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, roomId);

            _logger.LogInformation(
                "LEAVE ROOM — UserId: {UserId}, RoomId: {RoomId}",
                userId, roomId);

            await Clients.Group(roomId).SendAsync("UserLeft", new
            {
                userId,
                displayName = GetDisplayName(),
                roomId
            });
        }

        public async Task SendMessage(string roomId, string content)
        {
            var userId = GetUserId();

            if (string.IsNullOrWhiteSpace(content))
                throw new HubException("Tin nhắn không được để trống.");

            if (content.Length > 2000)
                throw new HubException("Tin nhắn không được quá 2000 ký tự.");

            try
            {
                var message = await _messageService.SaveMessageAsync(
                    roomId, userId, content);

                _logger.LogInformation(
                    "MESSAGE SENT — UserId: {UserId}, RoomId: {RoomId}, MsgId: {MsgId}",
                    userId, roomId, message.Id);

                await Clients.Group(roomId).SendAsync("ReceiveMessage", message);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new HubException(ex.Message);
            }
        }

        // ← thêm: Heartbeat — client gọi mỗi 30 giây để giữ trạng thái online
        public async Task Heartbeat()
        {
            var userId = GetUserId();
            var displayName = GetDisplayName();
            await _onlineService.SetOnlineAsync(userId, displayName);
        }

        // Client gọi: connection.invoke("StartTyping", roomId)
        public async Task StartTyping(string roomId)
        {
            var userId = GetUserId();
            var displayName = GetDisplayName();

            // Broadcast cho tất cả member trong phòng — TRỪ người đang gõ
            await Clients.OthersInGroup(roomId).SendAsync("UserTyping", new
            {
                userId,
                displayName,
                roomId
            });

            _logger.LogDebug(
                "TYPING — UserId: {UserId}, RoomId: {RoomId}",
                userId, roomId);
        }

        // Client gọi: connection.invoke("StopTyping", roomId)
        public async Task StopTyping(string roomId)
        {
            var userId = GetUserId();

            await Clients.OthersInGroup(roomId).SendAsync("UserStopTyping", new
            {
                userId,
                roomId
            });
        }

        // Client gọi: connection.invoke("DeleteMessage", messageId, roomId)
        public async Task DeleteMessage(string messageId, string roomId)
        {
            var userId = GetUserId();

            var deleted = await _messageService.DeleteMessageAsync(
                messageId, userId);

            if (!deleted)
                throw new HubException("Không thể xóa tin nhắn này.");

            // Thông báo cho cả phòng để client cập nhật UI
            await Clients.Group(roomId).SendAsync("MessageDeleted", new
            {
                messageId,
                roomId,
                deletedAt = DateTime.UtcNow
            });

            _logger.LogInformation(
                "MESSAGE DELETED — UserId: {UserId}, MessageId: {MsgId}",
                userId, messageId);
        }

        // ─── Helpers ─────────────────────────────────────────────────

        private string GetUserId() =>
            Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new HubException("Không xác định được user.");

        private string GetDisplayName() =>
            Context.User?.FindFirstValue("displayName") ?? "Unknown";
    }
}
