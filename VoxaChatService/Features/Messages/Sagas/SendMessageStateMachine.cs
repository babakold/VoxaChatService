using MassTransit;

namespace VoxaChatService.Features.Messages.Sagas;

public class SendMessageStateMachine : MassTransitStateMachine<SendMessageSaga>
{
    public State MessageStoredState { get; private set; } = null!;
    public State NotifiedState { get; private set; } = null!;
    public State CompletedState { get; private set; } = null!;

    public Event<SendMessageCommand> MessageSent { get; private set; } = null!;
    public Event<MessageStored> MessageStored { get; private set; } = null!;
    public Event<NotificationSent> NotificationSent { get; private set; } = null!;
    public Event<AuditLogged> AuditLogged { get; private set; } = null!;
    public Event<RevertMessageStore> RevertMessageStore { get; private set; } = null!;

    public SendMessageStateMachine()
    {
        InstanceState(x => x.CurrentState);

        Event(() => MessageSent, x => x.CorrelateById(m => m.MessageId, ctx => ctx.Message.MessageId));
        Event(() => MessageStored, x => x.CorrelateById(m => m.MessageId, ctx => ctx.Message.MessageId));
        Event(() => NotificationSent, x => x.CorrelateById(m => m.MessageId, ctx => ctx.Message.MessageId));
        Event(() => AuditLogged, x => x.CorrelateById(m => m.MessageId, ctx => ctx.Message.MessageId));

        Initially(
            When(MessageSent)
                .Then(ctx => ctx.Instance.MessageId = ctx.Data.MessageId)
                .Publish(ctx => new MessageStored(ctx.Data.MessageId, ctx.Data.RoomId))
                .TransitionTo(MessageStoredState)
        );

        During(MessageStoredState,
            When(MessageStored)
            .Then(ctx => Console.WriteLine($"[Saga] MessageStored OK for {ctx.Instance.MessageId}"))
            .Publish(ctx => new NotificationSent(ctx.Data.MessageId))
            .TransitionTo(NotifiedState)
            .Catch<Exception>(x => x
                .Then(ctx => Console.WriteLine($"[Saga] MessageStored failed, compensating..."))
                .Publish(ctx => new RevertMessageStore(ctx.Instance.MessageId))
                .Finalize()
            )
        );

        During(NotifiedState,
            When(NotificationSent)
                .Publish(ctx => new AuditLogged(ctx.Data.MessageId))
                .TransitionTo(CompletedState)
                .Finalize()
        );

        SetCompletedWhenFinalized();
    }
}