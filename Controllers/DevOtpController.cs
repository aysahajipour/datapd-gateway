using DataPdAI.Gateway.Interfaces;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Controllers;

[ApiController]
[Route("api/auth/otp/dev")]
public sealed class DevOtpController : ControllerBase
{
    private readonly IHostEnvironment _environment;
    private readonly IDevelopmentOtpStore _store;
    private readonly GatewayDbContext _db;

    public DevOtpController(
        IHostEnvironment environment,
        IDevelopmentOtpStore store,
        GatewayDbContext db)
    {
        _environment = environment;
        _store = store;
        _db = db;
    }

    [HttpGet("latest")]
    public async Task<IActionResult> Latest(
        [FromQuery] string? phoneNumber,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        if (!PhoneNormalizer.TryNormalize(phoneNumber, out var phone))
            return BadRequest(new { error = "Invalid phone number." });

        if (!_store.TryGet(phone, out var entry) || entry is null)
            return NotFound();

        var challenge = await _db.OtpCodes
            .AsNoTracking()
            .Where(x => x.PhoneNumber == phone && x.UsedAt == null)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (challenge is null ||
            challenge.ExpiresAt <= DateTime.UtcNow ||
            !OtpGenerator.FixedTimeEquals(ApiKeyHasher.ComputeHash(entry.Code), challenge.CodeHash))
        {
            return NotFound();
        }

        return Ok(new
        {
            phoneNumber = PhoneNormalizer.Mask(phone),
            code = entry.Code
        });
    }
}
