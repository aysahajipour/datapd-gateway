namespace DataPdAI.Gateway.Persistence.Entities;
public sealed class AdminRoleEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Other";
    public string PermissionsJson { get; set; } = "[]";
    public int Revision { get; set; } = 1;
}
public sealed class AdminMembershipEntity
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
}
public sealed class AdminSecurityAuditEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ActorId { get; set; }
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public string Details { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
