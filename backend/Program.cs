using System.Security.Cryptography;
using System.Text;
using AuthService.Application.Common;
using AuthService.Infrastructure;
using AuthService.Infrastructure.Persistence;
using FormBuilderWithAnalytics.src.Application.Interfaces;
using FormBuilderWithAnalytics.src.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Vercel передаёт PORT и шлёт трафик на него. Локальный `dotnet run` PORT не задаёт
// и остаётся на адресе из launchSettings.
var listenPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(listenPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{listenPort}");
}

UseExternalDatabaseUrlIfNeeded(builder);
EnsureProductionSecrets(builder);

if (builder.Environment.IsProduction())
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        // Адрес прокси Vercel не входит в список loopback, без очистки схема запроса остаётся http
        // и refresh-cookie уйдёт без флага Secure.
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

// 1. Регистрация JWT-аутентификации (устраняет ошибку 500 с No authenticationScheme)
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
    };
});

builder.Services.AddAuthorization();

builder.Services.AddControllers();

// Регистрация сервисов приложения
builder.Services.AddScoped<IAuthService, FormBuilderWithAnalytics.src.Infrastructure.Services.AuthService>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IFormsService, FormsService>();
builder.Services.AddScoped<IQuestionsService, QuestionsService>();

// --- Swagger/OpenAPI ---
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "FormBuilderWithAnalytics API",
        Version = "v1",
        Description = "API сервиса форм/опросов: health-эндпоинты и авторизация (register, login, logout, refresh)."
    });

    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }

    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Введите токен в формате: Bearer ваш_токен"
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

if (app.Environment.IsProduction())
{
    app.UseForwardedHeaders();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "FormBuilderWithAnalytics API v1");
    });

    app.UseHttpsRedirection();
}

app.UseDefaultFiles();
app.UseStaticFiles();

// 2. Строгий порядок middleware: сначала аутентификация, затем авторизация
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    var indexPath = Path.Combine(app.Environment.WebRootPath ?? string.Empty, "index.html");
    if (!File.Exists(indexPath))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.SendFileAsync(indexPath);
});

await ApplyDatabaseMigrationsAsync(app);

app.Run();

static void UseExternalDatabaseUrlIfNeeded(WebApplicationBuilder builder)
{
    if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("DefaultConnection")))
    {
        return;
    }

    // Neon в Vercel кладёт строку в POSTGRES_URL_*, а не в ConnectionStrings__DefaultConnection.
    // Для миграций берём прямое подключение: pooled-строка через PgBouncer ломает EF Migrate.
    var external = builder.Configuration["POSTGRES_URL_NON_POOLING"]
        ?? builder.Configuration["DATABASE_URL_UNPOOLED"]
        ?? builder.Configuration["POSTGRES_URL"]
        ?? builder.Configuration["DATABASE_URL"];

    if (!string.IsNullOrWhiteSpace(external))
    {
        builder.Configuration["ConnectionStrings:DefaultConnection"] = ToNpgsqlConnectionString(external);
    }
}

// Neon отдаёт URI с channel_binding. Npgsql 8 такую пару не знает и рвёт подключение
// ещё до сети. Переводим URI в ключевую строку и оставляем только то, что понимает драйвер.
static string ToNpgsqlConnectionString(string value)
{
    if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        && !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        return value;
    }

    var uri = new Uri(value);
    var userInfo = Uri.UnescapeDataString(uri.UserInfo);
    var separator = userInfo.IndexOf(':');
    var username = separator >= 0 ? userInfo[..separator] : userInfo;
    var password = separator >= 0 ? userInfo[(separator + 1)..] : "";
    var sslMode = SslMode.Require;

    foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
    {
        var parts = pair.Split('=', 2);
        var key = Uri.UnescapeDataString(parts[0]);
        var pairValue = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : "";
        if (!key.Equals("sslmode", StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }

        sslMode = pairValue.ToLowerInvariant() switch
        {
            "disable" => SslMode.Disable,
            "allow" => SslMode.Allow,
            "prefer" => SslMode.Prefer,
            "verify-ca" => SslMode.VerifyCA,
            "verify-full" => SslMode.VerifyFull,
            _ => SslMode.Require
        };
    }

    return new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort || uri.Port < 1 ? 5432 : uri.Port,
        Database = uri.AbsolutePath.Trim('/'),
        Username = username,
        Password = password,
        SslMode = sslMode,
        MaxPoolSize = 5,
        Timeout = 15
    }.ConnectionString;
}

static void EnsureProductionSecrets(WebApplicationBuilder builder)
{
    if (!builder.Environment.IsProduction())
    {
        return;
    }

    // Хэши значений из репозитория. Сами строки в образ не кладём:
    // продакшен обязан получить другие значения из переменных окружения.
    const string LeakedDevJwtKeySha256 = "be44cccfd47e631ccc206d2f63b185464dc72539ba109fb86a8b79674edebb57";
    const string LeakedDevConnectionSha256 = "0018ab961f955a17573801bff2f72c33936ddb9b8b72c3c511e84b769250ff49";

    var jwtKey = builder.Configuration["Jwt:Key"];
    if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32 || Sha256(jwtKey) == LeakedDevJwtKeySha256)
    {
        throw new InvalidOperationException(
            "В Production задайте Jwt__Key длиннее 32 символов. Ключ из appsettings в репозитории использовать нельзя.");
    }

    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString) || Sha256(connectionString) == LeakedDevConnectionSha256)
    {
        throw new InvalidOperationException(
            "В Production задайте ConnectionStrings__DefaultConnection. Локальная строка postgres/postgres из репозитория не подходит.");
    }
}

static string Sha256(string value) =>
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

static async Task ApplyDatabaseMigrationsAsync(WebApplication app)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    const int maxAttempts = 10;

    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            logger.LogInformation(
                "Проверка подключения к PostgreSQL: {Attempt}/{MaxAttempts}",
                attempt,
                maxAttempts);

            if (await db.Database.CanConnectAsync())
            {
                await db.Database.MigrateAsync();
                logger.LogInformation("Миграции применены.");
                return;
            }

            logger.LogWarning("PostgreSQL пока недоступен.");
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException or ArgumentException)
        {
            // Текст исключения Npgsql содержит строку подключения. В лог пишем только тип.
            logger.LogWarning("Ошибка подключения к PostgreSQL ({ExceptionType}).", ex.GetType().Name);
        }

        if (attempt < maxAttempts)
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }

    throw new InvalidOperationException(
        "Не удалось подключиться к PostgreSQL и применить миграции.");
}
