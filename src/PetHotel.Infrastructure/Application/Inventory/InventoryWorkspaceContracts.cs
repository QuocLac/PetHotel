namespace PetHotel.Infrastructure.Application.Inventory;

public sealed record WorkspacePage<T>(IReadOnlyList<T> Items,int Total,int Page,int Size)
{
    public int Pages=>(int)Math.Max(1,((long)Total+Size-1)/Size);
}
public sealed record TypeWorkspaceQuery(string? Search=null,string? Species=null,string? Publication=null,bool IncludeRetired=false,int Page=1,int Size=20);
public sealed record RoomWorkspaceQuery(string? Search=null,Guid? TypeId=null,string? Species=null,string? Zone=null,string? Status=null,bool IncludeRetired=false,int Page=1,int Size=20);
public sealed record MaintenanceWorkspaceQuery(string? Search=null,Guid? TypeId=null,string? Status=null,DateOnly? From=null,DateOnly? To=null,bool IncludeHistory=false,int Page=1,int Size=20);
public sealed record TypeWorkspaceItem(TypeData Type,int Rooms,int ActiveRooms,int Photos,Guid? ThumbnailId);
public sealed record RoomWorkspaceItem(RoomData Room,string Species,int TypeMaxSlots,bool TypeActive);
public sealed record MaintenanceWorkspaceItem(BlockData Block,string RoomCode,Guid TypeId,string TypeName,bool RoomActive);
public sealed record AmenityWorkspaceItem(AmenityData Amenity,bool Linked,string? Note);
public sealed record TypeAmenityWorkspace(TypeData? Type,WorkspacePage<AmenityWorkspaceItem> Library,int LinkedCount);
public sealed record InventoryOverview(int ActiveTypes,int PublicationFlags,int ActiveRooms,int Cleaning,int Maintenance,int OutOfService,int MissingZones,
    IReadOnlyList<RoomWorkspaceItem> CleaningQueue,IReadOnlyList<MaintenanceWorkspaceItem> MaintenanceQueue);

public static class InventoryWorkspaceQueries
{
    public static string? Search(string? value)
    {
        if(!InventoryRules.Clean(value,150))throw new ArgumentException("Nội dung tìm kiếm chưa hợp lệ.");
        return string.IsNullOrWhiteSpace(value)?null:value.Trim();
    }
    public static bool Species(string? value)=>value is null or "DOG" or "CAT";
    public static bool RoomStatus(string? value)=>value is null or "AVAILABLE" or "CLEANING" or "MAINTENANCE" or "OUT_OF_SERVICE";
    public static bool BlockStatus(string? value)=>value is null or "SCHEDULED" or "IN_PROGRESS" or "COMPLETED" or "CANCELLED";
}
