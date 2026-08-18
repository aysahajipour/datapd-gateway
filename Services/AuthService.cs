using BCryptLib = BCrypt.Net.BCrypt;
using BCrypt.Net;
using DataPdAI.Gateway.Contracts.Auth;
using DataPdAI.Gateway.Persistence;
using DataPdAI.Gateway.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataPdAI.Gateway.Services;

public sealed class AuthService
{
    private readonly GatewayDbContext _context;
    private readonly JwtService _jwt;

    public AuthService(
        GatewayDbContext context,
        JwtService jwt)
    {
        _context = context;
        _jwt = jwt;
    }

    public async Task<string> Register(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var name = request.Name.Trim();

        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.");

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.");

        if (string.IsNullOrWhiteSpace(request.Password))
            throw new ArgumentException("Password is required.");

        if (request.Password.Length < 8)
            throw new ArgumentException(
                "Password must be at least 8 characters.");

        var exists = await _context.Users
            .AnyAsync(x => x.Email == email);

        if (exists)
            throw new InvalidOperationException(
                "A user with this email already exists.");

        string? phone = null;
        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            if (!PhoneNormalizer.TryNormalize(request.PhoneNumber, out phone))
                throw new ArgumentException("Invalid phone number.");

            var phoneTaken = await _context.Users
                .AnyAsync(x => x.PhoneNumber == phone);

            if (phoneTaken)
                throw new InvalidOperationException(
                    "This phone number is already registered.");
        }

        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = email,
            Name = name,
            PasswordHash = BCryptLib.HashPassword(request.Password),
            PhoneNumber = phone,
            PhoneVerified = false,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        _context.Users.Add(user);

        await _context.SaveChangesAsync();

        return _jwt.GenerateToken(user);
    }

    public async Task<string> Login(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.");

        if (string.IsNullOrWhiteSpace(request.Password))
            throw new ArgumentException("Password is required.");

        var user = await _context.Users
            .FirstOrDefaultAsync(x => x.Email == email);

        if (user == null || !user.IsActive)
            throw new UnauthorizedAccessException(
                "Invalid email or password.");

        var validPassword = BCryptLib.Verify(
            request.Password,
            user.PasswordHash);

        if (!validPassword)
            throw new UnauthorizedAccessException(
                "Invalid email or password.");

        user.LastLogin = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return _jwt.GenerateToken(user);
    }
}
