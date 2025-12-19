using HealthChecks.UI.Client;
using MassTransit;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using StackExchange.Redis;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using VoxaChatService.Contracts;
using VoxaChatService.Data;
using VoxaChatService.Domain;
using VoxaChatService.Features.Messages.GetRecent;
using VoxaChatService.Features.Messages.Send;
using VoxaChatService.Features.Realtime;
using VoxaChatService.Infrastructure.Caching;
using VoxaChatService.Infrastructure.Idempotency;
using VoxaChatService.Infrastructure.Sharding;
using VoxaChatService.Services.Auth;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();

builder.Host.UseSerilog();

builder.Logging.AddConsole();

//Db
builder.Services.AddDbContext<VoxaChatDbContext>(opt => {

    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
    .EnableSensitiveDataLogging()
    .EnableDetailedErrors();

    });

builder.Services.Configure<ShardingOptions>(builder.Configuration.GetSection("Sharding"));
builder.Services.AddSingleton<IShardResolver, HashRingShardResolver>();
builder.Services.AddScoped<ShardedChatContextFactory>();

// JWT options
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));

// JWT Auth
var jwt = builder.Configuration.GetSection("Jwt");
var key = Encoding.UTF8.GetBytes(jwt["Key"]!);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt["Issuer"],
            ValidateAudience = true,
            ValidAudience = jwt["Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(10)
        };
    });

builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("UserOnly", p => p.RequireAuthenticatedUser());
});

// Redis 
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
    ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379"));

builder.Services.AddSignalR();

// Redis Backplane (برای scale افقی)
builder.Services.AddSignalR()
    .AddStackExchangeRedis(builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379",
        options => { options.Configuration.ChannelPrefix = "voxa"; });

// MassTransit
builder.Services.AddMassTransit(x =>
{
    x.UsingRabbitMq((ctx, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        // اگه خواستی endpointهای خود API هم مصرف‌کننده داشته باشن:
        cfg.ConfigureEndpoints(ctx);
    });

    x.AddEntityFrameworkOutbox<VoxaChatDbContext>(o =>
    {
        o.UseSqlServer();             // دیتابیس SQL Server
        o.UseBusOutbox();             // به MassTransit متصل می‌کنه
        o.QueryDelay = TimeSpan.FromSeconds(5); // هر چند ثانیه flush کنه
    });
});

// DI
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddSingleton<ITokenStore, RedisTokenStore>();

builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));
builder.Services.AddScoped<IRoomCache, RoomCache>();
builder.Services.AddScoped<IRequestStore, RequestStore>();


builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();



builder.Services.AddRateLimiter(options =>
{
    // 1) محدودیت لاگین: 5 درخواست در 1 دقیقه برای هر IP
    options.AddPolicy("login", context =>
    {
        // IP کاربر را به عنوان کلید Rate Limit بگیر
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,                  // حداکثر ۵ درخواست
            Window = TimeSpan.FromMinutes(1), // در هر دقیقه
            QueueLimit = 0                    // بدون صف انتظار
        });
    });

    // 2) عمومی: توکن‌باکت برای پیام‌ها: 30 rq/min برای هر UserId
    options.AddPolicy("messages", ctx =>
    {
        var userId = ctx.User?.FindFirst("sub")?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "anon";
        return RateLimitPartition.GetTokenBucketLimiter(userId, _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = 30,
            TokensPerPeriod = 30,
            ReplenishmentPeriod = TimeSpan.FromMinutes(1),
            AutoReplenishment = true,
            QueueLimit = 5,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        });
    });
});



builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService("Voxa"))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddEntityFrameworkCoreInstrumentation()
        .AddConsoleExporter())
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddRuntimeInstrumentation()
        .AddHttpClientInstrumentation()
        .AddConsoleExporter()
        .AddPrometheusExporter());

builder.Services.AddHealthChecks()
    .AddSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")!)
    .AddRedis(builder.Configuration.GetConnectionString("Redis")!)
    .AddRabbitMQ("amqp://guest:guest@localhost:5672");


var app = builder.Build();

app.Use(async (ctx, next) =>
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    await next();
    sw.Stop();
    var path = ctx.Request.Path;
    var status = ctx.Response.StatusCode;
    app.Logger.LogInformation("HTTP {Path} -> {Status} in {Elapsed}ms", path, status, sw.ElapsedMilliseconds);
});


app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();
app.UseAuthorization();

app.MapHub<ChatHub>("/hubs/chat");

app.UseRateLimiter();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapPrometheusScrapingEndpoint();

// Endpoint: ساخت اتاق
app.MapPost("/api/rooms", async (CreateRoomRequest req, VoxaChatDbContext db) =>
{
    var exists = await db.Rooms.AnyAsync(r => r.Name == req.Name);
    if (exists) return Results.Conflict("room name already exists");

    var room = new ChatRoom { Id = Guid.NewGuid(), Name = req.Name };
    db.Rooms.Add(room);
    await db.SaveChangesAsync();
    return Results.Created($"/api/rooms/{room.Id}", new RoomResponse(room.Id, room.Name, room.CreatedAt));
}).RequireAuthorization("UserOnly");

// Endpoint: ارسال پیام (IdempotencyKey اجباری)
app.MapPost("/api/messages", async (
    SendMessageRequest req,
    ClaimsPrincipal user,
    IMediator mediator) =>
{
    var userId = Guid.Parse(user.FindFirst("sub")!.Value);
    var result = await mediator.Send(new SendMessageCommand(userId, req));
    return Results.Ok(result);
}).RequireAuthorization("UserOnly")
.RequireRateLimiting("messages"); ;

// Endpoint: گرفتن پیام‌های اخیر
app.MapGet("/api/messages/recent", async (
    Guid roomId, int limit, DateTime? before, IMediator mediator) =>
{
    limit = Math.Clamp(limit <= 0 ? 50 : limit, 1, 200);
    var result = await mediator.Send(new GetRecentMessagesQuery(
        new GetRecentMessagesRequest(roomId, limit, before)));
    return Results.Ok(result);
}).RequireAuthorization("UserOnly");

// Auth endpoints
app.MapPost("/api/auth/register", async (RegisterRequest req, IUserService users) =>
{
    var exists = await users.FindByUsernameAsync(req.Username, default);
    if (exists is not null) return Results.Conflict("username already exists");

    var user = await users.CreateAsync(req.Username, req.Password, default);
    return Results.Created($"/api/users/{user.Id}", new { user.Id, user.Username });
});

app.MapPost("/api/auth/login", async (
    LoginRequest req,
    IUserService users,
    IJwtTokenService jwtSvc,
    ITokenStore tokenStore,
    IConfiguration cfg) =>
{
    var user = await users.FindByUsernameAsync(req.Username, default);
    if (user is null) return Results.Unauthorized();

    var ok = await users.VerifyPasswordAsync(user, req.Password);
    if (!ok) return Results.Unauthorized();

    var (access, exp) = jwtSvc.CreateAccessToken(user.Id, user.Username);

    var refresh = jwtSvc.CreateRefreshToken();
    var days = int.Parse(cfg["Jwt:RefreshTokenDays"]!);
    await tokenStore.StoreRefreshTokenAsync(user.Id, refresh, DateTime.UtcNow.AddDays(days));

    return Results.Ok(new AuthResponse(access, refresh));
}).RequireRateLimiting("login");

app.MapPost("/api/auth/refresh", async (
    AuthResponse body, // AccessToken, RefreshToken
    IJwtTokenService jwtSvc,
    ITokenStore tokenStore) =>
{
    // ساده: userId را از AccessToken قبلی استخراج کن (در عمل: validate با handler بدون lifetime)
    var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
    var token = handler.ReadJwtToken(body.AccessToken);
    var userIdClaim = token.Claims.FirstOrDefault(c => c.Type == "sub")?.Value;
    if (userIdClaim is null) return Results.Unauthorized();

    if (!Guid.TryParse(userIdClaim, out var userId)) return Results.Unauthorized();

    var valid = await tokenStore.ValidateRefreshTokenAsync(userId, body.RefreshToken);
    if (!valid) return Results.Unauthorized();

    // rotate
    await tokenStore.InvalidateRefreshTokenAsync(userId, body.RefreshToken);
    var newRefresh = jwtSvc.CreateRefreshToken();
    await tokenStore.StoreRefreshTokenAsync(userId, newRefresh, DateTime.UtcNow.AddDays(7));

    var (newAccess, _) = jwtSvc.CreateAccessToken(userId, token.Claims.First(c => c.Type == "unique_name").Value);
    return Results.Ok(new AuthResponse(newAccess, newRefresh));
});

// نمونه‌ی endpoint محافظت‌شده
app.MapGet("/api/me", () => "ok").RequireAuthorization("UserOnly");

app.Run();
