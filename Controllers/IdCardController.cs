using Microsoft.AspNetCore.Mvc;
using TwainScanner.Components;

namespace TwainScanner.Controllers
{
    [ApiController]
    [Route("thai-national-id-card-reader")]
    public class IdCardController : ControllerBase
    {
        [HttpGet("execute")]
        public IActionResult Execute([FromQuery] string? reader = null)
        {
            try
            {
                var service = new IdCardReaderService();
                var result = service.ReadCard(reader);
                if (result == null)
                    return NotFound(new { error = "No card or reader found" });
                return Ok(result);
            }
            catch (Exception ex)
            {
                Program.Log($"[IdCard] Execute error: {ex.Message}");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("readers")]
        public IActionResult GetReaders()
        {
            try
            {
                var readers = IdCardReaderService.GetAllReaders();
                return Ok(readers);
            }
            catch (Exception ex)
            {
                Program.Log($"[IdCard] GetReaders error: {ex.Message}");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }
}
