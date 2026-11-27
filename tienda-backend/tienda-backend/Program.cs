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

// Rellena el índice de búsqueda de los productos que se crearon antes de que
// existiera la columna
builder.Services.AddScoped<BuscadorSeeder>();

// Las opciones de entrega se generan del perfil del vendedor
builder.Services.AddScoped<OpcionesEntregaSync>();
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

// Borrado de imágenes en Cloudinary.
// Firmar el borrado exige el API Secret (Cloudinary:ApiSecret en user secrets),
// y por eso esto vive aquí y no en el navegador: quien tenga ese secreto puede
// borrar cualquier imagen de la cuenta.
builder.Services.AddHttpClient<ImagenesCloudinaryService>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(15);
});

// Resolver enlaces de mapa. AllowAutoRedirect en false para ir salto a salto:
// las coordenadas suelen venir en la URL de destino y así se leen sin descargar
// la página entera.
builder.Services.AddHttpClient<EnlacesMapaService>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(12);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false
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
//
// Si falla, la aplicación arranca igual: un problema al sembrar el catálogo no
// debe dejar sin servicio a los pedidos que ya existen. El caso típico es una
// migración pendiente, y así queda escrito en el log en vez de tumbar el arranque.
using (var scope = app.Services.CreateScope())
{
    var registro = scope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("Inicio");

    try
    {
        var seeder = scope.ServiceProvider.GetRequiredService<CategoriaSeeder>();
        await seeder.SembrarAsync();
    }
    catch (Exception ex)
    {
        registro.LogError(ex,
            "No se pudieron sembrar las categorías. Si la base no tiene las columnas " +
            "nuevas, falta aplicar la migración (Update-Database).");
    }

    // Aparte del anterior: que falle uno no debe impedir el otro
    try
    {
        var buscador = scope.ServiceProvider.GetRequiredService<BuscadorSeeder>();
        await buscador.RellenarAsync();
    }
    catch (Exception ex)
    {
        registro.LogError(ex, "No se pudo rellenar el índice de búsqueda de los productos.");
    }
}

app.UseCors("Angular");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<PedidosHub>("/hubs/pedidos");

app.Run();
