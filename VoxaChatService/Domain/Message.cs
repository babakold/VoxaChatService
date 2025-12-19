namespace VoxaChatService.Domain;

public class Message
{
    public Guid Id { get; set; }
    public Guid RoomId { get; set; }
    public Guid SenderId { get; set; }
    public string Content { get; set; } = default!;
    public DateTime SentAt { get; set; } = DateTime.UtcNow;

    // برای جلوگیری از ارسال تکراری
    public string IdempotencyKey { get; set; } = default!;
}
