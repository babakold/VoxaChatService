using MediatR;
using VoxaChatService.Contracts;

namespace VoxaChatService.Features.Messages.Send;

public record SendMessageCommand(Guid UserId, SendMessageRequest Request) : IRequest<MessageResponse>;