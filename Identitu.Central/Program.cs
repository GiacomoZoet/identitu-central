using System.Text;
using Identitu.Central.Data;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Dashboard", policy =>
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// MySQL via Pomelo EF Core
var connectionString = builder.Configuration.GetConnectionString("Default")!;
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// Bind Jwt section to JwtConfig POCO
builder.Services.Configure<JwtConfig>(builder.Configuration.GetSection("Jwt"));

// Fail fast if JWT secret is not configured or too short
var jwtSecret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
    throw new InvalidOperationException(
        "Jwt:Secret must be at least 32 characters. Set the Jwt__Secret environment variable.");

// JWT Bearer authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Keep claim names exactly as issued (e.g. "role", "sub"); otherwise the
        // legacy inbound map rewrites "role" to a long URI and the Owner policy's
        // RequireClaim("role", ...) never matches (→ 403 on a valid token).
        options.MapInboundClaims = false;

        var jwtSection = builder.Configuration.GetSection("Jwt");
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSection["Issuer"],
            ValidAudience = jwtSection["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSection["Secret"]!))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Owner", policy => policy.RequireClaim("role", "owner"));
});

// Scoped, not singleton: AuthService depends on AppDbContext (scoped).
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ClientService>();
builder.Services.AddScoped<AccessService>();
builder.Services.AddScoped<OwnerAuthService>();
builder.Services.AddScoped<StatsService>();

var app = builder.Build();

app.UseCors("Dashboard");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
