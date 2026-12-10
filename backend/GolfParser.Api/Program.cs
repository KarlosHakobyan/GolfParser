
using System.Text;
using GolfParser.Api.Data;
using GolfParser.Api.Models;
using GolfParser.Api.Services.Calculations;
using GolfParser.Api.Services.Parsing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ======================================================
// JWT CONFIGURATION
// ======================================================

var jwtSection = builder.Configuration.GetSection("Auth:Jwt");
var signingKey = jwtSection["SigningKey"];

if (string.IsNullOrWhiteSpace(signingKey) ||
    Encoding.UTF8.GetByteCount(signingKey) < 32)
{
    throw new InvalidOperationException(
        "Configure Auth:Jwt:SigningKey with a secret of at least 32 bytes."
    );
}

// ======================================================
// CONTROLLERS & SWAGGER
// ======================================================

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the access token returned by POST /api/auth/login."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ======================================================
// CORS
// ======================================================

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:5173",
                "https://golfparser.pages.dev"
            )
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// ======================================================
// DATABASE
// ======================================================

builder.Services.AddDbContext<GolfDbContext>(options =>
{
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    );
});

// ======================================================
// PASSWORD HASHING
// ======================================================

builder.Services.AddScoped<
    IPasswordHasher<AppUser>,
    PasswordHasher<AppUser>
>();

// ======================================================
// JWT AUTHENTICATION
// ======================================================

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSection["Issuer"] ?? "GolfParser",

            ValidateAudience = true,
            ValidAudience = jwtSection["Audience"] ?? "GolfParser.Client",

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(signingKey)
            ),

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization();

// ======================================================
// HTTP CLIENTS
// ======================================================

builder.Services.AddHttpClient("leaderboard", client =>
{
    client.Timeout = TimeSpan.FromSeconds(25);

    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "Mozilla/5.0 (compatible; GolfParser/1.0)"
    );
});

builder.Services.AddHttpClient<SportradarGolfClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

// ======================================================
// APPLICATION SERVICES
// ======================================================

builder.Services.AddScoped<ITournamentParser, ParserRouter>();

builder.Services.Configure<SportradarOptions>(
    builder.Configuration.GetSection("Sportradar")
);

builder.Services.AddScoped<GolfCalculationEngine>();

// ======================================================
// BUILD APPLICATION
// ======================================================

var app = builder.Build();

// ======================================================
// MIDDLEWARE
// ======================================================

app.UseCors("frontend");

app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// ======================================================
// DATABASE INITIALIZATION
// ======================================================

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<GolfDbContext>();

    // Create database schema if the database is empty.
    await db.Database.EnsureCreatedAsync();

    // EnsureCreated does not add new tables to an existing database.
    // Create Users table idempotently to preserve existing data.
    await db.Database.ExecuteSqlRawAsync("""
        IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.Users (
                Id INT IDENTITY(1,1) NOT NULL
                    CONSTRAINT PK_Users PRIMARY KEY,

                Username NVARCHAR(100) NOT NULL,

                PasswordHash NVARCHAR(500) NOT NULL,

                Role NVARCHAR(30) NOT NULL
                    CONSTRAINT DF_Users_Role DEFAULT ('User'),

                IsActive BIT NOT NULL
                    CONSTRAINT DF_Users_IsActive DEFAULT (1),

                CreatedAtUtc DATETIME2 NOT NULL
                    CONSTRAINT DF_Users_CreatedAtUtc
                    DEFAULT (SYSUTCDATETIME())
            );

            CREATE UNIQUE INDEX IX_Users_Username
                ON dbo.Users(Username);
        END
        """);

    // ==================================================
    // BOOTSTRAP ADMIN
    // ==================================================

    var bootstrapUsername =
        builder.Configuration["Auth:BootstrapAdmin:Username"];

    var bootstrapPassword =
        builder.Configuration["Auth:BootstrapAdmin:Password"];

    if (!string.IsNullOrWhiteSpace(bootstrapUsername) &&
        !string.IsNullOrWhiteSpace(bootstrapPassword))
    {
        var normalizedUsername = bootstrapUsername.Trim();

        if (!await db.Users.AnyAsync(
            x => x.Username == normalizedUsername))
        {
            if (bootstrapPassword.Length < 12)
            {
                throw new InvalidOperationException(
                    "Bootstrap admin password must contain at least 12 characters."
                );
            }

            var admin = new AppUser
            {
                Username = normalizedUsername,
                Role = "Admin"
            };

            var hasher =
                scope.ServiceProvider
                    .GetRequiredService<IPasswordHasher<AppUser>>();

            admin.PasswordHash = hasher.HashPassword(
                admin,
                bootstrapPassword
            );

            db.Users.Add(admin);

            await db.SaveChangesAsync();
        }
    }
}

// ======================================================
// RUN
// ======================================================

app.Run();
