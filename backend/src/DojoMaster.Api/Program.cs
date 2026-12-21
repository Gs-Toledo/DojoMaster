using System.Text;
using System.Text.Json.Serialization;
using DojoMaster.Api.Configuration;
using DojoMaster.Api.Security;
using DojoMaster.Infrastructure;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Common;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

ProductionStartupValidator.ValidateOrThrow(
    builder.Configuration,
    builder.Environment.IsProduction());

if (builder.Environment.IsProduction())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(opts =>
    {
        opts.IncludeScopes = true;
        opts.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        opts.UseUtcTimestamp = true;
    });
}

builder.Services
    .AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressModelStateInvalidFilter = true;
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDojoMasterRateLimiting(builder.Configuration);

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:3000"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("WebApp", policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Total-Count", "X-Page", "X-Page-Size")
            .AllowCredentials();
    });
});

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
var jwtKey = jwtSection["Key"]
    ?? throw new InvalidOperationException("Jwt:Key configuration is missing.");
var jwtIssuer = jwtSection["Issuer"] ?? "DojoMaster.Api";
var jwtAudience = jwtSection["Audience"] ?? "DojoMaster.Client";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            NameClaimType = "sub",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        options.Events = new JwtBearerEvents
        {
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."));
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("PlatformAdminOnly", policy => policy.RequireRole("SuperAdmin"))
    .AddPolicy("AdminOnly", policy => policy.RequireRole("Admin").RequireClaim("academy_id"))
    .AddPolicy("TeacherOrAdmin", policy => policy.RequireRole("Admin", "Teacher").RequireClaim("academy_id"))
    .AddPolicy("Authenticated", policy => policy.RequireAuthenticatedUser());

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DevelopmentDataSeeder.SeedAsync(db);
}

app.UseCors("WebApp");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<MustChangePasswordMiddleware>();

app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync(ct);
        if (!canConnect)
        {
            return Results.Json(
                new { status = "Unhealthy", database = "Disconnected", timestampUtc = DateTime.UtcNow },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Ok(new
        {
            status = "Healthy",
            database = "Connected",
            timestampUtc = DateTime.UtcNow
        });
    }
    catch
    {
        return Results.Json(
            new { status = "Unhealthy", database = "Error", timestampUtc = DateTime.UtcNow },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous();

app.MapControllers();

app.Run();

public partial class Program;
