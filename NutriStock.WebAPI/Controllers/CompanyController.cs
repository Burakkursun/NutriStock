using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriStock.Application.Company;

namespace NutriStock.WebAPI.Controllers
{
    /// <summary>
    /// Sprint 15 — singleton company profile.
    ///   GET /api/Company/profile  — current profile or 404 (then mobile shows onboarding)
    ///   PUT /api/Company/profile  — create or update (admin)
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class CompanyController : ControllerBase
    {
        private readonly IMediator _mediator;
        public CompanyController(IMediator mediator) { _mediator = mediator; }

        [HttpGet("profile")]
        public async Task<IActionResult> GetProfile()
        {
            var dto = await _mediator.Send(new GetCompanyProfileQuery());
            if (dto == null)
                return NotFound(new { success = false, message = "Profil tanımlanmamış." });
            return Ok(new { success = true, profile = dto });
        }

        [HttpPut("profile")]
        [Authorize(Policy = "CanManage")]
        public async Task<IActionResult> Upsert([FromBody] UpsertCompanyProfileCommand cmd)
        {
            if (cmd == null || string.IsNullOrWhiteSpace(cmd.Name))
                return BadRequest(new { success = false, message = "Firma adı zorunlu." });
            try
            {
                var dto = await _mediator.Send(cmd);
                return Ok(new { success = true, profile = dto });
            }
            catch (ArgumentException ax)
            {
                return BadRequest(new { success = false, message = ax.Message });
            }
        }
    }
}
