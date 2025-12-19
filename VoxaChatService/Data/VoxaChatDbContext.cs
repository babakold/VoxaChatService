using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using VoxaChatService.Domain;

namespace VoxaChatService.Data;

public class VoxaChatDbContext : DbContext
{
    public VoxaChatDbContext(DbContextOptions<VoxaChatDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<ChatRoom> Rooms => Set<ChatRoom>();

    // MassTransit Outbox
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<OutboxState> OutboxStates => Set<OutboxState>();


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        modelBuilder.Entity<ChatRoom>()
            .HasIndex(r => r.Name)
            .IsUnique();

        modelBuilder.Entity<Message>()
            .HasIndex(m => new { m.RoomId, m.SentAt });

        modelBuilder.Entity<Message>()
            .HasIndex(m => m.IdempotencyKey)
            .IsUnique();

        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();

        base.OnModelCreating(modelBuilder);
    }

}
