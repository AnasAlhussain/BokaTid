using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using BokaTid.Api.Auth;
using BokaTid.Api.Data;
using BokaTid.Api.Domain;
using BokaTid.Api.Infrastructure;
using BokaTid.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ---------- Loggning (Serilog, konfigureras i appsettings.json) ----------
    builder.Services.AddSerilog((services, config) => config
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    // ---------- Databas ----------
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    builder.Services.AddDbContext<AppDbContext>(options =>
    {
        if (!string.IsNullOrWhiteSpace(connectionString))
            options.UseSqlServer(connectionString);
    });

    // ---------- Identity (färdig, beprövad lösning för användare, lösenord och roller) ----------
    builder.Services
        .AddIdentityCore<AppUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            options.Lockout.AllowedForNewUsers = true;
        })
        .AddRoles<IdentityRole>()
        .AddEntityFrameworkStores<AppDbContext>()
        .AddSignInManager();

    // ---------- JWT ----------
    builder.Services.AddOptions<JwtOptions>()
        .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
        .Validate(o => o.Key.Length >= 32,
            "Jwt:Key saknas eller är för kort (minst 32 tecken). Sätt den med: dotnet user-secrets set \"Jwt:Key\" \"<hemlig nyckel>\"")
        .ValidateOnStart();

    var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.MapInboundClaims = false; // behåll "sub" och "role" som de är
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwt.Issuer,
                ValidateAudience = true,
                ValidAudience = jwt.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = AppClaims.Name,
                RoleClaimType = AppClaims.Role,
            };

            // Varje anrop: kontrollera att kontot fortfarande är aktivt och har samma roll som i token.
            // Ett inaktiverat konto eller en ändrad roll slutar då gälla direkt, inte först när token går ut.
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var userId = context.Principal?.GetUserId();
                    var tokenRole = context.Principal?.FindFirst(AppClaims.Role)?.Value;
                    var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
                    var user = userId is null ? null : await userManager.FindByIdAsync(userId);

                    if (user is null || !user.IsActive)
                    {
                        context.Fail("Kontot finns inte eller är inaktiverat.");
                        return;
                    }

                    var roles = await userManager.GetRolesAsync(user);
                    if (tokenRole is null || !roles.Contains(tokenRole))
                        context.Fail("Rollen har ändrats. Logga in igen.");
                },
            };
        });

    builder.Services.AddAuthorization();
    builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, LoggingAuthorizationResultHandler>();

    // ---------- Rate limiting på inloggning/registrering (skydd mot brute force) ----------
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy("auth", httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
    });

    // ---------- CORS: bara React-appen får anropa API:t från webbläsaren ----------
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    builder.Services.AddCors(options => options.AddPolicy("frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()));

    // ---------- Applikationstjänster ----------
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddHttpContextAccessor();
    builder.Services.Configure<BookingOptions>(builder.Configuration.GetSection(BookingOptions.SectionName));

    builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
    builder.Services.AddScoped<ITokenService, TokenService>();
    builder.Services.AddScoped<IAuditService, AuditService>();
    builder.Services.AddScoped<IAuthService, AuthService>();
    builder.Services.AddScoped<IBookingService, BookingService>();
    builder.Services.AddScoped<ITimeSlotService, TimeSlotService>();
    builder.Services.AddScoped<IServiceCatalogService, ServiceCatalogService>();
    builder.Services.AddScoped<IUserAdminService, UserAdminService>();
    builder.Services.AddScoped<DbSeeder>();

    // ---------- API ----------
    builder.Services.AddControllers()
        .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    // Enum som text (t.ex. "Booked") även i OpenAPI-dokumentet, som annars visar dem som heltal.
    builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
    builder.Services.AddHealthChecks();

    var app = builder.Build();

    // ---------- Middleware-pipeline (ordningen spelar roll) ----------
    app.UseExceptionHandler();
    app.UseStatusCodePages();
    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseSerilogRequestLogging(options =>
    {
        // Lägg till användar-id i request-loggen (aldrig token eller lösenord).
        options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
            diagnostics.Set("UserId", httpContext.User.GetUserId() ?? "anonym");
    });

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", "BokaTid API v1");
            options.DocumentTitle = "BokaTid API";
            options.EnablePersistAuthorization(); // token finns kvar efter omladdning av sidan
        });
    }
    else
    {
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseCors("frontend");
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();
    app.MapHealthChecks("/health");

    await app.InitializeDatabaseAsync();

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "BokaTid API kunde inte starta");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Gör Program åtkomlig för integrationstester (WebApplicationFactory).</summary>
public partial class Program;
