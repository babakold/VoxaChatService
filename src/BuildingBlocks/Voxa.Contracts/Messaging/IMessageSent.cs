using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Voxa.Contracts.Messaging;

public interface IMessageSent
{
    Guid MessageId { get; }
    Guid RoomId { get; }
    Guid SenderId { get; }
    string Content { get; }
    DateTime SentAt { get; }
}
