using MassTransit;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using VoxaChatService.Data;
using VoxaChatService.Features.Messages.Sagas;

namespace Voxa.Worker.Consumers;

public class RevertMessageStoreConsumer : IConsumer<RevertMessageStore>
{
    private readonly VoxaChatDbContext _db;
    public RevertMessageStoreConsumer(VoxaChatDbContext db) => _db = db;

    public async Task Consume(ConsumeContext<RevertMessageStore> ctx)
    {
        var msg = await _db.Messages.FindAsync(ctx.Message.MessageId);
        if (msg is not null)
        {
            _db.Messages.Remove(msg);
            await _db.SaveChangesAsync();
            Console.WriteLine($"[Saga Compensation] Message {msg.Id} removed.");
        }
    }
}
