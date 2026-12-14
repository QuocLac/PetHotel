namespace PetHotel.Infrastructure.Application.Inventory;

public sealed record InventoryActor(Guid Id, string Stamp, string Role, string? IpHash = null, string? IpKey = null);
public sealed record InventoryResult(int Status, string Message = "Đã lưu thay đổi.", Guid? Id = null, IReadOnlyDictionary<string,string>? Errors = null,bool CommitUnknown=false,string? ErrorCode=null)
{ public bool Success => Status is >= 200 and < 400; }
public sealed record InventoryIntent(Guid OperationId, Guid ActorId, string Action, Guid RootId, string Version, DateTimeOffset Expires);
public sealed record InventoryForm(string Intent, string Version);
public sealed record TypeInput(string Code, string Name, string Slug, string ShortSummary, string Description, string TargetSpecies,
    decimal MinWeightKg, decimal MaxWeightKg, decimal? MaxCombinedWeightKg, int? MaxHeightCm, decimal AreaSqm,
    int? LengthCm, int? WidthCm, int? HeightCm, int MaxSlotsPerRoom, string? SuitabilityNote, int DisplayOrder);
public sealed record RoomInput(Guid RoomTypeId, string RoomCode, string FloorOrZone, int SlotCapacity = 1, string? Notes = null);
public sealed record BlockInput(string BlockType, DateOnly StartDate, DateOnly EndDate, string Reason);
public sealed record AmenityInput(string Code, string Name, string Category, string? IconKey, bool IsFilterable, bool IsActive);
public sealed record AmenityData(Guid Id, AmenityInput Value, string Version);
public sealed record RoomTypeConstraints(Guid TypeId, string Species, decimal MinWeightInclusive, decimal MaxWeightInclusive,
    int MaxSlots, decimal? MaxCombined, int? MaxHeight, decimal Area, int? Length, int? Width, int? Height, string Version)
{ public string? ManualFitChecks => MaxHeight.HasValue ? "HEIGHT_UNMEASURED" : null; }
public sealed record TypeData(Guid Id, TypeInput Value, bool Active, bool Published, string Version);
public sealed record BlockData(Guid Id, Guid RoomId, string Type, DateOnly Start, DateOnly End, string Status, string? Reason);
public sealed record RoomData(Guid Id, Guid TypeId, string TypeName, string Code, string? Zone, int Capacity, string Status, bool Active,
    string Version, string? Notes, IReadOnlyList<BlockData> Blocks)
{
    public Guid? ThumbnailId {get;init;}
}
public sealed record InventoryPage(IReadOnlyList<TypeData> Types, IReadOnlyList<RoomData> Rooms, int Total, int Page, int Size,int RoomTotal=0,int RoomPage=1,Guid? FilterTypeId=null,bool IncludeRetired=false);
public interface IInventoryAdminService
{
    Task<InventoryOverview> Overview(InventoryActor actor,CancellationToken ct=default);
    Task<WorkspacePage<TypeWorkspaceItem>> SearchTypes(InventoryActor actor,TypeWorkspaceQuery query,CancellationToken ct=default);
    Task<WorkspacePage<RoomWorkspaceItem>> SearchRooms(InventoryActor actor,RoomWorkspaceQuery query,CancellationToken ct=default);
    Task<WorkspacePage<MaintenanceWorkspaceItem>> MaintenanceQueue(InventoryActor actor,MaintenanceWorkspaceQuery query,CancellationToken ct=default);
    Task<TypeAmenityWorkspace?> TypeAmenities(InventoryActor actor,Guid? typeId,int page=1,int size=20,bool includeInactive=false,CancellationToken ct=default);
    Task<InventoryPage> List(InventoryActor actor, int page=1, int size=20, CancellationToken ct=default,Guid? typeId=null,int roomPage=1,bool includeRetired=false);
    Task<TypeData?> Type(InventoryActor actor, Guid id, CancellationToken ct=default);
    Task<RoomData?> Room(InventoryActor actor, Guid id, CancellationToken ct=default);
    Task<InventoryForm> Form(InventoryActor actor, string action, Guid root, CancellationToken ct=default,string? expectedVersion=null);
    Task<InventoryResult> SaveType(InventoryActor actor, Guid? id, TypeInput input, string intent, CancellationToken ct=default);
    Task<InventoryResult> SaveRoom(InventoryActor actor, Guid? id, RoomInput input, string intent, CancellationToken ct=default);
    Task<InventoryResult> TypeAction(InventoryActor actor, Guid id, string action, string intent, string? reason=null, CancellationToken ct=default);
    Task<InventoryResult> RoomAction(InventoryActor actor, Guid id, string action, string intent, string? reason=null, bool inspected=false, CancellationToken ct=default);
    Task<InventoryResult> Block(InventoryActor actor, Guid roomId, Guid? blockId, string action, BlockInput? input, string intent, bool inspected=false, CancellationToken ct=default);
    Task<IReadOnlyList<AmenityData>> Amenities(InventoryActor actor, CancellationToken ct=default);
    Task<InventoryResult> SaveAmenity(InventoryActor actor, Guid? id, AmenityInput input, string intent, CancellationToken ct=default);
    Task<InventoryResult> LinkAmenity(InventoryActor actor, Guid typeId, Guid amenityId, bool linked, string? note, string intent, CancellationToken ct=default);
}
public interface IInventoryOperationsReader
{ Task<InventoryPage?> Rooms(InventoryActor actor, Guid? typeId=null, string? zone=null, string? status=null, int page=1, int size=20, CancellationToken ct=default); }
public interface IInventoryCommitObserver
{ Task Observe(string point, CancellationToken ct); }
public sealed class InventoryCommitObserver : IInventoryCommitObserver
{ public Task Observe(string point, CancellationToken ct) => Task.CompletedTask; }
