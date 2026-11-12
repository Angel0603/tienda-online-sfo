using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tienda_backend.DTOs;
using tienda_backend.Models;
using tienda_backend.Services;

namespace tienda_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AuthService _authService;

        public AuthController(AuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            var response = await _authService.LoginAsync(request);
            if (response == null)
                return Unauthorized(new { message = "Correo o contraseña incorrectos" });

            return Ok(response);
        }

        /// <summary>
        /// Alta sin instancia de WhatsApp. Antes era pública, lo que dejaba a cualquiera
        /// crear vendedores; ahora solo un administrador puede usarla. El alta normal
        /// es POST /api/admin/vendedores, que además crea la instancia y da el QR.
        /// </summary>
        [HttpPost("register")]
        [Authorize(Roles = nameof(RolUsuario.Admin))]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            var vendedor = await _authService.RegisterAsync(request);
            if (vendedor == null)
                return BadRequest(new { message = "El correo ya está registrado" });

            return Ok(new { message = "Vendedor registrado correctamente", id = vendedor.Id });
        }
    }
}
