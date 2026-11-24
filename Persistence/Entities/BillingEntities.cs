namespace DataPdAI.Gateway.Persistence.Entities;

public sealed class SubscriptionPlanEntity
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public long PriceToman { get; set; }
    public int DurationDays { get; set; } = 30;
    public int MonthlyRequestLimit { get; set; }
    public bool IsActive { get; set; } = true;
    public int Revision { get; set; } = 1;
}
public sealed class UserSubscriptionEntity
{
    public Guid UserId { get; set; }
    public string PlanId { get; set; } = "";
    public string PlanName { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public int MonthlyRequestLimit { get; set; }
    public bool IsCancelled { get; set; }
    public int Revision { get; set; } = 1;
}
public sealed class SubscriptionOrderEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid? SalesOwnerId { get; set; }
    public Guid RequestId { get; set; }
    public string PlanId { get; set; } = "";
    public string PlanName { get; set; } = "";
    public long PriceToman { get; set; }
    public int DurationDays { get; set; }
    public int MonthlyRequestLimit { get; set; }
    public string Status { get; set; } = "Pending";
    public string? PaymentReference { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
}
