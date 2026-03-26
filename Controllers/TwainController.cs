using Microsoft.AspNetCore.Mvc;
using TwainScanner.Components;
using TwainScanner.Models;

namespace TwainScanner.Controllers
{
    [Route("apiClient/Wia")]
    [ApiController]
    public class TwainController : ControllerBase
    {
        [HttpGet("GetDeviceWiaALL")]
        public ActionResult<List<ResponseAllDevice>> GetDeviceWiaALL()
        {
            Program.Log("[API] GetDeviceWiaALL called");
            List<ResponseAllDevice>? result = null;
            Exception? error = null;

            var thread = new Thread(() =>
            {
                try
                {
                    result = TwainScannerService.GetAllDevices();
                    Program.Log($"[API] GetAllDevices returned {result?.Count} device(s)");
                }
                catch (Exception ex)
                {
                    error = ex;
                    Program.Log("[API][ERROR] " + ex);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (error != null)
                return StatusCode(500, new { error = error.Message });

            return Ok(result);
        }
    }
}
