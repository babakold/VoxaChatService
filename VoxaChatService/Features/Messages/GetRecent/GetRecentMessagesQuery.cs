using MediatR;
using VoxaChatService.Contracts;

namespace VoxaChatService.Features.Messages.GetRecent;

public record GetRecentMessagesQuery(GetRecentMessagesRequest Request) : IRequest<PagedMessagesResponse>;
