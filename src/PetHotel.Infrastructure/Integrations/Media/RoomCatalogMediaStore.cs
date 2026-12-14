using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Pets;
namespace PetHotel.Infrastructure.Integrations.Media;
public sealed class RoomCatalogMediaStore(string? root,bool development,string contentRoot) : IRoomCatalogMediaStore
{
    private readonly LocalPetMediaStore store=new(root,development,contentRoot);
    public Task<string> Write(ProcessedPetPhoto photo,CancellationToken ct)=>store.Write(photo,ct);
    public Task<byte[]?> Read(string reference,bool thumbnail,CancellationToken ct)=>store.Read(reference,thumbnail,ct);
    public Task Delete(string reference,CancellationToken ct)=>store.Delete(reference,ct);
}
