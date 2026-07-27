using System.ComponentModel.DataAnnotations;

namespace DataPdAI.Gateway.Contracts;

public sealed class CreateApiKeyRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Owner { get; init; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string Role { get; init; } = "Standard";

    [Range(1, 1_000_000)]
    public int RequestsPerMinute { get; init; } = 60;

    [Range(1, int.MaxValue)]
    public int TokensPerMinute { get; init; } = 60000;

    public List<string> AllowedModels { get; init; } = new();

    public DateTime? ExpiresAt { get; init; }
}