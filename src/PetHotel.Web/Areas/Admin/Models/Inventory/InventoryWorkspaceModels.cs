using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;

namespace PetHotel.Web.Areas.Admin.Models.Inventory;

public sealed class InventoryWorkspaceModels
{
    public string Section{get;set;}="overview";
    public string TypeSection{get;set;}="overview";
    public string? Search{get;set;}
    public string? Species{get;set;}
    public string? PublicationFilter{get;set;}
    public string? Zone{get;set;}
    public string? Status{get;set;}
    public bool History{get;set;}
    public bool SelectingType{get;set;}
    public string? Origin{get;set;}
    public DateOnly? From{get;set;}
    public DateOnly? To{get;set;}
    public InventoryOverview? Overview{get;set;}
    public WorkspacePage<TypeWorkspaceItem>? Types{get;set;}
    public WorkspacePage<RoomWorkspaceItem>? Rooms{get;set;}
    public WorkspacePage<MaintenanceWorkspaceItem>? Maintenance{get;set;}
    public TypeAmenityWorkspace? Amenities{get;set;}
    public PublicRoomDetail? Publication{get;set;}
    public Guid? SelectedPhotoId{get;set;}
    public string? PricingSection{get;set;}
    public int TypeRoomCount{get;set;}

    public static string SpeciesName(string value)=>value=="DOG"?"Chó":"Mèo";
    public static string PublicationName(TypeData type,PublicRoomDetail? preview=null)=>!type.Active?"Đã ngừng sử dụng":!type.Published?"Chưa công bố":preview?.Findings?.Count>0?"Đã bật công bố, cần kiểm tra điều kiện":"Đang bật công bố";
    public static string BlockName(string value)=>value switch{"SCHEDULED"=>"Đã lên lịch","IN_PROGRESS"=>"Đang thực hiện","COMPLETED"=>"Đã hoàn tất","CANCELLED"=>"Đã hủy",_=>"Cần kiểm tra"};
    public static string HistoryValue(bool value)=>value?"true":"false";
    public static string Link(string path,params (string Key,object? Value)[] values)=>Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(path,values.Where(x=>x.Value is not null).ToDictionary(x=>x.Key,x=>x.Value is bool b?HistoryValue(b):Convert.ToString(x.Value,System.Globalization.CultureInfo.InvariantCulture)));
}
