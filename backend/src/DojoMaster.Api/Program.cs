using System.Text;
using DojoMaster.Api.Common;
using DojoMaster.Api.Common.Storage;
using DojoMaster.Api.Data;
using DojoMaster.Api.Features.Academies;
using DojoMaster.Api.Features.Auth;
using DojoMaster.Api.Features.Comorbidities;
using DojoMaster.Api.Features.Lgpd;
using DojoMaster.Api.Features.Pdf;
using DojoMaster.Api.Features.Students;
using DojoMaster.Api.Features.Teachers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();
builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
builder.Services.AddSingleton<IEnrollmentPdfGenerator, QuestPdfEnrollmentPdfGenerator>();
builder.Services.AddScoped<ILgpdService, LgpdService>();
builder.Services.AddHostedService<RetentionPurgeWorker>();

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
    .AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"))
    .AddPolicy("TeacherOrAdmin", policy => policy.RequireRole("Admin", "Teacher"))
    .AddPolicy("Authenticated", policy => policy.RequireAuthenticatedUser());

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapAcademyEndpoints();
app.MapAuthEndpoints();
app.MapTeacherEndpoints();
app.MapPublicEnrollmentEndpoints();
app.MapStudentEndpoints();
app.MapComorbidityEndpoints();
app.MapPdfEndpoints();
app.MapLgpdEndpoints();

app.Run();

public partial class Program;
