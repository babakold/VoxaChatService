
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using VoxaChatService.Features.Messages.Sagas;
using MassTransit.EntityFrameworkCoreIntegration;
using MassTransit;

namespace Voxa.Worker.Infrastructure.Data;

public class VoxaSagaDbContext : SagaDbContext
{
    public VoxaSagaDbContext(DbContextOptions options) : base(options) { }

    protected override IEnumerable<ISagaClassMap> Configurations
    {
        get { yield return new SendMessageSagaMap(); }
    }
}

public class SendMessageSagaMap : SagaClassMap<SendMessageSaga>
{
    protected override void Configure(EntityTypeBuilder<SendMessageSaga> entity, ModelBuilder model)
    {
        entity.Property(x => x.MessageId);
        entity.Property(x => x.CurrentState);
    }
}
