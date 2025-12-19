namespace VoxaChatService.Contracts;

public record SendMessageRequest(Guid RoomId, string Content, string IdempotencyKey);
public record MessageResponse(Guid Id, Guid RoomId, Guid SenderId, string Content, DateTime SentAt);

public record GetRecentMessagesRequest(Guid RoomId, int Limit = 50, DateTime? Before = null);
public record PagedMessagesResponse(IReadOnlyList<MessageResponse> Items, string? Cursor);