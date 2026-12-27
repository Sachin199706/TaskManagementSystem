using System.Text;
using BuildingBlocks.Messaging;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NotificationService.API.Consumers;
using NotificationService.API.Data;
using NotificationService.API.Emails;
using NotificationService.API.Hubs;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<NotificationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Database")));
builder.Services.AddMassTransit(bus =>
{
    bus.AddConsumer<TaskActivityConsumer>();
    bus.AddConsumer<SendEmailConsumer>();
    bus.AddConsumer<SendEmailFailedConsumer>();
    bus.UsingConfiguredRabbitMq(builder.Configuration);
});
builder.Services.AddOptions<EmailOptions>().Bind(builder.Configuration.GetSection("SendGrid"))
    .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.From), "SendGrid:From is not set. See the README.")
    .ValidateOnStart();
builder.Services.AddHttpClient<IEmailSender, SendGridEmailSender>();
builder.Services.AddHttpClient<UserContacts>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Services:UserService"]
        ?? throw new InvalidOperationException("Services:UserService is not set."));
    client.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, SubjectUserIdProvider>();

// The browser opens the SignalR connection straight to this service, not through the gateway
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var jwtKey = builder.Configuration["Jwt:Key"];
if (jwtKey is not { Length: >= 32 })
    throw new InvalidOperationException(
        "Jwt:Key is not set or is shorter than 32 characters. See the README for how to create one.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        RoleClaimType = "Role" // Set by the User service
    };
    options.Events = new JwtBearerEvents
    {
        // Browsers cannot set headers on a WebSocket, so SignalR sends the token in the address
        OnMessageReceived = context =>
        {
            if (context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                context.Token = (string?)context.Request.Query["access_token"] ?? context.Token;
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks().AddDbContextCheck<NotificationDbContext>();

var app = builder.Build();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");
app.MapHub<NotificationHub>("/hubs/notifications");

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync();
}

app.Run();

public partial class Program;
