namespace PetHotel.Infrastructure.Application.Auth;

public interface IAuthEmailQueue
{
    bool Enabled { get; }
    string EnvironmentMode => "SANDBOX";
    string Protect(string token);
}
