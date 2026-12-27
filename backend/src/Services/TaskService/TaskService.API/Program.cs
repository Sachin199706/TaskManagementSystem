using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TaskService.API.Health;
using TaskService.API.Middleware;
using TaskService.API.Security;
using TaskService.Application;
using TaskService.Application.Common.Interfaces;
using TaskService.Infrastructure;
using TaskService.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddTransient<ForwardTokenHandler>();
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration).AddHttpMessageHandler<ForwardTokenHandler>();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState.Values
                .SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToArray();
            return new BadRequestObjectResult(new { error = errors.FirstOrDefault(), errors });
        });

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
});
builder.Services.AddAuthorization();
builder.Services.AddSystemHealthChecks(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<TaskDbContext>().Database.MigrateAsync();
}

app.Run();

public partial class Program;
