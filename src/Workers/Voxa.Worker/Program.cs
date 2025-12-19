using MassTransit;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using Voxa.Worker;
using Voxa.Worker.Consumers;
using Voxa.Worker.Infrastructure.Data;
using VoxaChatService.Features.Messages.Sagas;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddDbContext<VoxaSagaDbContext>(opt =>
{
    opt.UseSqlServer(builder.Configuration.GetConnectionString("SagaDB")
        ?? "Server=.;Database=VoxaSagaDB;Trusted_Connection=True;TrustServerCertificate=True");
});

builder.Services.Configure<RealtimeCacheOptions>(builder.Configuration.GetSection("RealtimeCache"));

// Redis
builder.Services.AddSingleton<IConnectionMultiplexer>(
    _ => ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379"));

// SignalR (فقط اگر در API میزبان Hub هستی)
builder.Services.AddSignalR()
    .AddStackExchangeRedis(builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379");

// MassTransit
builder.Services.AddMassTransit(x =>
{

    x.AddSagaStateMachine<SendMessageStateMachine, SendMessageSaga>()
        .EntityFrameworkRepository(r =>
        {
            r.ConcurrencyMode = ConcurrencyMode.Pessimistic;
            r.AddDbContext<DbContext, VoxaSagaDbContext>((provider, dbBuilder) =>
            {
                dbBuilder.UseSqlServer(
                    builder.Configuration.GetConnectionString("SagaDB")
                    ?? "Server=.;Database=VoxaSagaDB;Trusted_Connection=True;TrustServerCertificate=True");
            });
        });


    x.AddConsumer<MessageSentConsumer>();

    x.UsingRabbitMq((ctx, cfg) =>
    {
        cfg.Host("localhost", "/", h => { h.Username("guest"); h.Password("guest"); });

        cfg.ReceiveEndpoint("voxa.broadcast", e =>
        {
            e.ConfigureConsumer<MessageSentConsumer>(ctx);

            // نمونه سیاست‌های پایه Retry (اختیاری)
            e.UseMessageRetry(r => r.Interval(5, TimeSpan.FromSeconds(2)));
        });
    });
});

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
