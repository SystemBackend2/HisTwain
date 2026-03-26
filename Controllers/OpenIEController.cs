using Microsoft.AspNetCore.Mvc;

namespace TwainScanner.Controllers
{
    [ApiController]
    [Route("open-ie")]
    public class OpenIEController : ControllerBase
    {
        [HttpGet("execute")]
        public IActionResult Execute([FromQuery] string url)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(url))
                    return BadRequest(new { error = "url parameter is required" });

                System.Diagnostics.Process.Start(
                    @"c:\program files\internet explorer\iexplore.exe", url);

                Program.Log($"[OpenIE] Opened: {url}");
                return Ok(new { success = true, url });
            }
            catch (Exception ex)
            {
                Program.Log($"[OpenIE] Error: {ex.Message}");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }
}
