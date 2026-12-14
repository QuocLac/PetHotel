namespace PetHotel.Infrastructure.Domain;

public sealed class GroomingPhoto
{
    public Guid Id { get; set; }
    public Guid AppointmentId { get; set; }
    public string StorageKey { get; set; } = "";
    public string Stage { get; set; } = "";
    public Guid UploadedByUserId { get; set; }
    public DateTime UploadedAtUtc { get; set; }
}
