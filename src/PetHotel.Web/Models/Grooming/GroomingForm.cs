namespace PetHotel.Web.Models.Grooming;

public sealed class GroomingForm
{
    public Guid PetId { get; set; }
    public Guid[] Services { get; set; } = [];
    public string Coat { get; set; } = "SHORT";
    public DateOnly? Date { get; set; }
    public DateTime? LocalStart { get; set; }
    public string? Note { get; set; }
    public string? QuoteProof { get; set; }
    public bool Accepted { get; set; }
}
