using ChatApp.Application.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ChatApp.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class MessageController : ControllerBase
    {
        private readonly IMessageService _messageService;

        public MessageController(IMessageService messageService) =>
            _messageService = messageService;

        // GET /rooms/{roomId}/messages?before=2026-04-01T00:00:00Z&take=20
        [HttpGet("{roomId}")]
        public async Task<IActionResult> GetHistory(
            string roomId,
            [FromQuery] DateTime? before,
            [FromQuery] int take = 20)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            try
            {
                // Giới hạn take tối đa 50
                take = Math.Min(take, 50);

                var result = await _messageService.GetHistoryAsync(
                    roomId, userId, before, take);
                return Ok(result);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Forbid();
            }
        }

        // POST /rooms/{roomId}/messages/read — đánh dấu đã đọc
        [HttpPost("read")]
        public async Task<IActionResult> MarkAsRead(string roomId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            await _messageService.MarkAsReadAsync(roomId, userId);
            return NoContent();
        }
    }
}
