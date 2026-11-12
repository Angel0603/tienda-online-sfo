using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tienda_backend.Services;

namespace tienda_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ImagenesController : ControllerBase
    {
        private readonly BgClearService _bgClear;

        public ImagenesController(BgClearService bgClear)
        {
            _bgClear = bgClear;
        }

        [HttpPost("quitar-fondo")]
        [RequestSizeLimit(26_214_400)] // 25 MB, el máximo de BGClear
        public async Task<IActionResult> QuitarFondo(IFormFile imagen, CancellationToken ct)
        {
            if (imagen == null || imagen.Length == 0)
                return BadRequest(new { message = "Falta la imagen." });

            if (!imagen.ContentType.StartsWith("image/"))
                return BadRequest(new { message = "El archivo no es una imagen." });

            var png = await _bgClear.QuitarFondoAsync(imagen, ct);

            if (png == null)
                return StatusCode(502, new { message = "No se pudo quitar el fondo." });

            return File(png, "image/png");
        }
    }
}