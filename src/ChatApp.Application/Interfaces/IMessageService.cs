using ChatApp.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.Interfaces
{
    public interface IMessageService
    {
        Task<MessageDto> SaveMessageAsync(string roomId, string userId, string content);
        Task<PagedMessagesDto> GetHistoryAsync(string roomId, string userId, DateTime? before, int take = 20);
        Task MarkAsReadAsync(string roomId, string userId);
        Task<bool> DeleteMessageAsync(string messageId, string userId);
    }
}
