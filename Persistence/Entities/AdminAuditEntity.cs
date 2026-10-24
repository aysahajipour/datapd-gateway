namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class AdminAuditEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ActorId { get; set; }
    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool PreviousActive { get; set; }
    public bool Active { get; set; }
    public int? PreviousLimit { get; set; }
    public int? Limit { get; set; }
    public bool PreviousAdmin { get; set; }
    public bool Admin { get; set; }
}
