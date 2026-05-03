using ChatApp.Application.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ChatApp.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class RoomController : ControllerBase
    {
        private readonly IRoomService _roomService;
        private readonly IOnlineService _onlineService;

        public RoomController(IRoomService roomService, IOnlineService onlineService)
        {
            _roomService = roomService;
            _onlineService = onlineService;

        }

        // GET /rooms — tất cả phòng public
        [HttpGet]
        public async Task<IActionResult> GetAll() =>
            Ok(await _roomService.GetAllAsync());

        // GET /rooms/mine — phòng của tôi
        [HttpGet("mine")]
        public async Task<IActionResult> GetMine()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            return Ok(await _roomService.GetMyRoomsAsync(userId));
        }

        // POST /rooms — tạo phòng mới
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateRoomRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var room = await _roomService.CreateAsync(
                request.Name, request.Description, request.IsPrivate, userId);
            return Ok(room);
        }

        // POST /rooms/{id}/join — tham gia phòng
        [HttpPost("{id}/join")]
        public async Task<IActionResult> Join(string id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var joined = await _roomService.JoinAsync(id, userId);

            return joined
                ? Ok(new { message = "Tham gia phòng thành công." })
                : BadRequest(new { error = "Bạn đã ở trong phòng này rồi." });
        }

        // DELETE /rooms/{id}/leave — rời phòng
        [HttpDelete("{id}/leave")]
        public async Task<IActionResult> Leave(string id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var left = await _roomService.LeaveAsync(id, userId);

            return left ? NoContent() : NotFound();
        }

        // GET /rooms/{id}/members — xem thành viên + online status
        [HttpGet("{id}/members")]
        public async Task<IActionResult> GetMembers(string id)
        {
            var members = await _roomService.GetMembersAsync(id);
            var userIds = members.Select(m => m.UserId).ToList();

            // Kết hợp DB (danh sách member) với Redis (ai online)
            var onlineStatuses = await _onlineService
                .GetOnlineUsersInRoomAsync(userIds);

            var result = members.Select(m =>
            {
                var status = onlineStatuses.FirstOrDefault(o => o.UserId == m.UserId);
                return new
                {
                    m.UserId,
                    m.DisplayName,
                    m.Role,
                    m.JoinedAt,
                    IsOnline = status?.IsOnline ?? false
                };
            });

            return Ok(result);
        }
    }

    public record CreateRoomRequest(
        string Name,
        string? Description = null,
        bool IsPrivate = false);
}
