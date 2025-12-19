using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Voxa.Contracts.Messaging;

namespace VoxaChatService.Features.Realtime;

[Authorize]
public class ChatHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var user = Context.User?.Identity?.Name ?? Context.User?.FindFirst("unique_name")?.Value;
        Console.WriteLine($"[Hub] {user} connected.");
        await base.OnConnectedAsync();
    }

    public async Task JoinRoom(Guid roomId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, roomId.ToString());
        Console.WriteLine($"[Hub] Joined room {roomId}");
    }

    public async Task LeaveRoom(Guid roomId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, roomId.ToString());
        Console.WriteLine($"[Hub] Left room {roomId}");
    }

    public async Task SendMessage(Guid roomId, string content)
    {
        // در عمل، این باید بره API → Save → Publish → Broadcast از طریق Consumer
        // ولی برای تست اولیه:
        await Clients.Group(roomId.ToString()).SendAsync("ReceiveMessage", new
        {
            RoomId = roomId,
            Sender = Context.User?.FindFirst("unique_name")?.Value,
            Content = content,
            SentAt = DateTime.UtcNow
        });
    }
}
