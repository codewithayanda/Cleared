using Cleared.Application.Abstractions;
using Cleared.Application.Vat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cleared.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/vat")]
public sealed class VatController(VatService vatService, ITenantContext tenantContext) : ControllerBase
{
    [HttpGet("periods/current")]
    public async Task<ActionResult<CurrentVatPeriodResponse>> GetCurrentPeriod(CancellationToken cancellationToken)
    {
        var result = await vatService.GetCurrentPeriodAsync(tenantContext.TenantId, cancellationToken);

        return result is null ? NotFound() : Ok(result);
    }
}
