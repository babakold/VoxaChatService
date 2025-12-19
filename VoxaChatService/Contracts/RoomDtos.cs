namespace VoxaChatService.Contracts;

public record CreateRoomRequest(string Name);
public record RoomResponse(Guid Id, string Name, DateTime CreatedAt);