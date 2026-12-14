using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pets;
namespace PetHotel.Infrastructure.Application.Catalog;
public interface IRoomCatalogMediaStore : IPetMediaStore;
public sealed record CatalogImageResult(int Status,byte[]? Bytes=null);
public sealed record CatalogMediaPage(TypeData Type,IReadOnlyList<CatalogPhoto> Photos);
public interface ICatalogMediaService
{
    Task<CatalogMediaPage?> List(InventoryActor actor,Guid typeId,CancellationToken ct=default);
    Task<CatalogImageResult> Image(Guid photoId,bool thumb,InventoryActor? actor=null,Guid? typeId=null,CancellationToken ct=default);
    Task<InventoryResult> Upload(InventoryActor actor,Guid typeId,IReadOnlyList<PetPhotoUpload> files,string source,string? caption,bool rights,string intent,CancellationToken ct=default);
    Task<InventoryResult> Change(InventoryActor actor,Guid typeId,Guid photoId,string action,string? source,string? caption,bool rights,int order,string intent,CancellationToken ct=default);
}
public static class CatalogSource
{
    public static bool Valid(string? source)=>source is "ACTUAL" or "ILLUSTRATION";
    public static string Encode(string source,string? caption)=>$"[{source}] {InventoryRules.Text(caption)}";
    public static string Kind(string? value)=>value?.StartsWith("[ACTUAL] ",StringComparison.Ordinal)==true?"ACTUAL":value?.StartsWith("[ILLUSTRATION] ",StringComparison.Ordinal)==true?"ILLUSTRATION":"UNCONFIRMED";
    public static string Label(string? value)=>KindLabel(Kind(value));
    public static string KindLabel(string kind)=>kind switch {"ACTUAL"=>"Ảnh thực tế do khách sạn cung cấp","ILLUSTRATION"=>"Ảnh tham khảo",_=>"Chưa xác nhận nguồn ảnh"};
    public static string Caption(string? value)=>Kind(value) switch {"ACTUAL"=>value![9..],"ILLUSTRATION"=>value![15..],_=>value??""};
}
