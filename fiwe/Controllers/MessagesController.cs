using fiwe.Models;
using fiwe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace fiwe.Controllers
{
    [ApiController]
    [Authorize]
    [Route("[controller]")]
    public class MessagesController : BaseApiController
    {
        private const int MessagesCountByChatDueLoading = 5;
        private readonly IMessageService _messageService;
        private readonly IHubContext<ChatHub> _hubContext;
        public MessagesController(IMessageService messageService, IHubContext<ChatHub> hubContext)
        {
            _messageService = messageService;
            _hubContext = hubContext;
        }

        [HttpGet, Route("GetAllMyChats")]
        public async Task<IActionResult> GetAllMyChats()
        {
            if (string.IsNullOrEmpty(CurrentUserId))
            {
                return Unauthorized();
            }

            var chats = await _messageService.GetChatsByUserIdAsync(CurrentUserId);
            
            return Ok(chats);
        }

        [HttpGet, Route("{chatId}/Messages")]
        public async Task<IActionResult> GetMessagesAsync(string chatId)
        {
            if (string.IsNullOrEmpty(CurrentUserId))
            {
                return Unauthorized();
            }

            var messages = await _messageService.GetMessagesFromChatAsync(CurrentUserId, chatId, MessagesCountByChatDueLoading);

            return Ok(messages);
        }


        [HttpPost, Route("SendMessage")]
        public async Task<IActionResult> SendMessageAsync([FromBody] MessageViewModel model)
        {
            if (string.IsNullOrEmpty(CurrentUserId))
            {
                return Unauthorized();
            }

            var sendMessageResult = await _messageService.SendMessageAsync(CurrentUserId, model);

            // Всем подключениям получателей, а не только группе открытого чата (#56):
            // счётчики непрочитанных обновляются и у чатов, которые сейчас не открыты
            await _hubContext.Clients.Users(sendMessageResult.Recipients.ToList())
                .SendAsync("ReceiveMessage", model.ChatId, sendMessageResult.Recipients, sendMessageResult.MessageId);

            return Ok(sendMessageResult.MessageId);
        }

        /// <summary>
        /// Пользователь дочитал чат до этого сообщения (#56). Возвращает, сколько непрочитанных в чате осталось.
        /// Все устройства пользователя получают «ChatRead» — прочитанное на одном устройстве гасит счётчики на остальных.
        /// </summary>
        [HttpPost, Route("{messageId}/MarkAsRead")]
        public async Task<IActionResult> MarkAsReadAsync(string messageId)
        {
            if (string.IsNullOrEmpty(CurrentUserId))
            {
                return Unauthorized();
            }

            var result = await _messageService.MarkAsReadAsync(CurrentUserId, messageId);
            if (result is not { } read)
            {
                return NotFound();
            }

            await _hubContext.Clients.User(CurrentUserId).SendAsync("ChatRead", read.ChatId, read.UnreadCount);
            return Ok(read.UnreadCount);
        }


        [HttpGet, Route("{messageId}/GetMessage")]
        public async Task<IActionResult> GetMessageByIdAsync(string messageId)
        {
            if (string.IsNullOrEmpty(CurrentUserId))
            {
                return Unauthorized();
            }

            var encriptedMessage = await _messageService.GetMessageByIdAsync(CurrentUserId, messageId);
            return Ok(encriptedMessage);
        }

        [HttpPost, Route("RemoveOldMessages")]
        public async Task<IActionResult> RemoveOldMessagesAsync()
        {
            if (string.IsNullOrEmpty(CurrentUserId))
            {
                return Unauthorized();
            }

            await _messageService.RemoveOldMessagesAsync(CurrentUserId);
            return Ok();
        }

        [HttpPost, Route("DeleteMessages")]
        public async Task<IActionResult> DeleteMessagesAsync([FromBody] DeleteMessagesViewModel model)
        {
            if (string.IsNullOrEmpty(CurrentUserId))
            {
                return Unauthorized();
            }

            if (model.MessageIds is not { Count: > 0 })
            {
                return BadRequest("No message IDs provided.");
            }

            await _messageService.DeleteMessagesAsync(CurrentUserId, model.MessageIds);
            return Ok();
        }
    }
}
