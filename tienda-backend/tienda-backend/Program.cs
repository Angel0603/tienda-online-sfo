using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Net.Http.Headers;
using System.Threading.RateLimiting;
using System.Text;
using tienda_backend.Data;
using tienda_backend.Hubs;
using tienda_backend.Services;

var builder = WebApplication.CreateBuilder(args);

// Controladores
builder.Services.AddControllers();

// Base de datos
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Servicios
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<PedidoService>();
builder.Services.AddScoped<CategoriaSeeder>();
builder.Services.AddHostedService<CancelacionPedidosService>();
builder.Services.AddHttpClient<BotService>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Bot:Url"] ?? "http://localhost:8000/");
    c.Timeout = TimeSpan.FromSeconds(15);
});

// Evolution API: una instancia de WhatsApp por vendedor.
// La apikey global va en user secrets (Evolution:ApiKey) y no sale del backend.
builder.Services.AddHttpClient<EvolutionService>(c =>
{
    var url = builder.Configuration["Evolution:Url"] ?? "http://localhost:8080/";
    if (!url.EndsWith('/')) url += "/";
    c.BaseAddress = new Uri(url);
    c.DefaultRequestHeaders.Add("apikey", builder.Configuration["Evolution:ApiKey"] ?? "");
    c.Timeout = TimeSpan.FromSeconds(30);
});

// SignalR
builder.Services.AddSignalR();

// JWT
var jwtKey = builder.Configuration["Jwt:Key"]!;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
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
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };

        // Permitir token via query string para SignalR
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                    context.Token = accessToken;
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

// Límite de intentos para consultar pedidos (evita probar los 10 000 códigos de 4 dígitos)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("consulta-pedido", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// CORS para Angular
builder.Services.AddCors(options =>
{
    options.AddPolicy("Angular", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddHttpClient<BgClearService>(client =>
{
    client.BaseAddress = new Uri("https://www.bgclear.ai/api/v1/");
    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", builder.Configuration["BgClear:ApiKey"]);
    client.Timeout = TimeSpan.FromSeconds(40);
});

var app = builder.Build();

// Catálogo de categorías: se siembra desde Data/categorias-seed.json.
// Es idempotente (compara por slug), así que correrlo en cada arranque no
// duplica nada y permite ampliar el archivo sin migraciones.
using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<CategoriaSeeder>();
    await seeder.SembrarAsync();
}

app.UseCors("Angular");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<PedidosHub>("/hubs/pedidos");

app.Run();
