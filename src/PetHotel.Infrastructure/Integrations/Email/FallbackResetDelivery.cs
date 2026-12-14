using PetHotel.Infrastructure.Application.Auth;
namespace PetHotel.Infrastructure.Integrations.Email;

// The committed EmailDispatchLog describes the fallback. Only a test host replaces this sink.
public sealed class FallbackResetDelivery : IEmailSenderPort
{
    public void Capture(Guid id, string email, string token) { }
}
