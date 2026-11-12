using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Infra;
using tienda_backend.Models;

namespace tienda_backend.Services
{
    public class AuthService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;

        public AuthService(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        public async Task<LoginResponse?> LoginAsync(LoginRequest request)
        {
            var email = (request.Email ?? "").Trim().ToLowerInvariant();

            var vendedor = await _context.Vendedores
                .FirstOrDefaultAsync(v => v.Email == email && v.Activo);

            if (vendedor == null) return null;

            if (!BCrypt.Net.BCrypt.Verify(request.Password, vendedor.PasswordHash))
                return null;

            var token = GenerarToken(vendedor);

            return new LoginResponse
            {
                Token = token,
                VendedorId = vendedor.Id.ToString(),
                Nombre = vendedor.Nombre,
                Email = vendedor.Email,
                Rol = vendedor.Rol.ToString()
            };
        }

        /// <summary>
        /// Alta directa. Se conserva para el primer vendedor y para pruebas; el alta
        /// normal pasa por el panel de administración, que además crea la instancia
        /// de WhatsApp. Por eso aquí el vendedor queda sin instancia.
        /// </summary>
        public async Task<Vendedor?> RegisterAsync(RegisterRequest request)
        {
            var email = (request.Email ?? "").Trim().ToLowerInvariant();

            var existe = await _context.Vendedores.AnyAsync(v => v.Email == email);
            if (existe) return null;

            var vendedor = new Vendedor
            {
                Nombre = (request.Nombre ?? "").Trim(),
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                WhatsappNumero = Telefono.NormalizarMx(request.WhatsappNumero)
                                 ?? request.WhatsappNumero ?? string.Empty,
                Rol = RolUsuario.Vendedor
            };

            _context.Vendedores.Add(vendedor);
            await _context.SaveChangesAsync();

            return vendedor;
        }

        private string GenerarToken(Vendedor vendedor)
        {
            var jwtKey = _configuration["Jwt:Key"]!;
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, vendedor.Id.ToString()),
                new Claim(ClaimTypes.Email, vendedor.Email),
                new Claim(ClaimTypes.Name, vendedor.Nombre),
                new Claim(ClaimTypes.Role, vendedor.Rol.ToString())
            };

            // Un admin también vende, así que lleva los dos roles: los endpoints de
            // vendedor le siguen funcionando igual y siguen filtrando por su propio id.
            if (vendedor.Rol == RolUsuario.Admin)
                claims.Add(new Claim(ClaimTypes.Role, RolUsuario.Vendedor.ToString()));

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddDays(7),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
