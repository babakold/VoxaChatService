using MassTransit;

namespace VoxaChatService.Features.Messages.Sagas;

public record SendMessageCommand(Guid MessageId, Guid RoomId, Guid SenderId, string Content);
public record MessageStored(Guid MessageId, Guid RoomId);
public record NotificationSent(Guid MessageId);
public record AuditLogged(Guid MessageId);
public record RevertMessageStore(Guid MessageId);

public class SendMessageSaga : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }
    public Guid MessageId { get; set; }
    public string CurrentState { get; set; } = string.Empty;
}
