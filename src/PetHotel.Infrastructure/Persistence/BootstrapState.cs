namespace PetHotel.Infrastructure.Persistence;

// Infrastructure marker only; no business data belongs in this table.
public sealed class BootstrapState
{
    public int Id { get; set; }
    public string Version { get; set; } = string.Empty;
}
