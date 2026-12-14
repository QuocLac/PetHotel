using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace PetHotel.Infrastructure.Application.Inventory;

public static partial class InventoryRules
{
    public static string Text(string? value) => (value??"").Trim().Normalize(NormalizationForm.FormKC);
    public static string? Optional(string? value){var text=Text(value);return text.Length==0?null:text;}
    public static string Zone(string? value) => Regex.Replace(Text(value), @"\s+", " ").ToUpperInvariant();
    public static bool Clean(string? value, int max, bool required=false, bool multiline=false) =>
        (!required || !string.IsNullOrWhiteSpace(value)) && (value?.Length??0)<=max && !(value??"").Any(c=>char.IsControl(c)&&(!multiline||c is not ('\r' or '\n' or '\t')));
    public static bool Code(string value, int max=32) => value.Length is >0 && value.Length<=max && Regex.IsMatch(value,@"^[A-Z0-9][A-Z0-9_-]*$");
    public static bool Decimal2(decimal value) => decimal.Round(value,2)==value;
    public static bool ParseDecimal(string? raw, out decimal value) { value=0; return raw is not null&&Regex.IsMatch(raw,@"^\d+(?:[.,]\d{1,2})?$")&&decimal.TryParse(raw.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value); }
    public static bool ParseMoney(string? raw, out decimal value) { value=0;return raw is not null&&Regex.IsMatch(raw,@"^\d{1,18}$")&&decimal.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out value); }
    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
    public static bool Paging(int page,int size)=>page is >=1 and <=1000000&&size is >=1 and <=50;
    public static IReadOnlyDictionary<string,string> Validate(TypeInput v)
    {
        var e=new Dictionary<string,string>(); void Bad(string key,bool valid,string message){if(!valid)e[key]=message;}
        Bad(nameof(v.Code),Code(v.Code),"Mã gồm chữ hoa, số, gạch nối; tối đa 32 ký tự.");
        Bad(nameof(v.Slug),v.Slug.Length<=140&&Regex.IsMatch(v.Slug,@"^[a-z0-9]+(?:-[a-z0-9]+)*$"),"Đường dẫn chỉ gồm chữ thường, số, gạch nối.");
        Bad(nameof(v.Name),Clean(v.Name,120,true),"Tên loại phòng từ 1–120 ký tự.");
        Bad(nameof(v.ShortSummary),Clean(v.ShortSummary,300,true),"Tóm tắt từ 1–300 ký tự.");
        Bad(nameof(v.Description),Clean(v.Description,2000,true,true),"Mô tả từ 1–2000 ký tự.");
        Bad(nameof(v.SuitabilityNote),Clean(v.SuitabilityNote,500,false,true),"Ghi chú tối đa 500 ký tự.");
        Bad(nameof(v.TargetSpecies),v.TargetSpecies is "DOG" or "CAT","Chọn chó hoặc mèo.");
        Bad(nameof(v.MinWeightKg),v.MinWeightKg>=0&&v.MinWeightKg<v.MaxWeightKg&&v.MaxWeightKg<=150&&Decimal2(v.MinWeightKg)&&Decimal2(v.MaxWeightKg),"Khoảng cân nặng phải tăng, trong 0–150 kg, tối đa 2 số lẻ.");
        Bad(nameof(v.MaxCombinedWeightKg),v.MaxCombinedWeightKg is null||v.MaxCombinedWeightKg>0&&v.MaxCombinedWeightKg<=200&&Decimal2(v.MaxCombinedWeightKg.Value),"Tổng cân nặng tối đa 200 kg.");
        Bad(nameof(v.AreaSqm),v.AreaSqm>0&&v.AreaSqm<=9999.99m&&Decimal2(v.AreaSqm),"Diện tích sử dụng phải lớn hơn 0.");
        Bad(nameof(v.LengthCm),(v.LengthCm is null&&v.WidthCm is null)||(v.LengthCm>0&&v.WidthCm>0&&v.AreaSqm<=decimal.Round((decimal)v.LengthCm.Value*v.WidthCm.Value/10000m,2,MidpointRounding.AwayFromZero)+.01m),"Nhập cả chiều dài và rộng; diện tích không vượt diện tích hình chữ nhật.");
        Bad(nameof(v.HeightCm),v.HeightCm is null or >0,"Chiều cao phải lớn hơn 0.");
        Bad(nameof(v.MaxHeightCm),v.MaxHeightCm is null or >0,"Giới hạn chiều cao phải lớn hơn 0.");
        Bad(nameof(v.MaxSlotsPerRoom),v.MaxSlotsPerRoom is >=1 and <=10,"Sức chứa cấu hình từ 1–10.");
        Bad(nameof(v.DisplayOrder),v.DisplayOrder>=0,"Thứ tự không âm.");return e;
    }
    public static bool CanShrink(int capacity,int openStays,IEnumerable<(int Count,int MaxSlot)> future) => capacity is >=1 and <=10&&openStays<=capacity&&future.All(x=>x.Count<=capacity&&x.MaxSlot<=capacity);
    public static bool Overlap(DateOnly a,DateOnly b,DateOnly c,DateOnly d)=>a<d&&c<b;
    public static readonly string[] BlockTypes=["DEEP_CLEANING","REPAIR_MAINTENANCE","QUARANTINE_SANITIZATION","OUT_OF_SERVICE"];
    public static readonly string[] AmenityCategories=["CLIMATE","SAFETY","COMFORT","PREFERENCE"];
    public static readonly string[] Icons=["home","paw","shield","heart","sun","snowflake","leaf","check","bed","camera"];
    public static string RoomStatus(string value)=>value switch{"AVAILABLE"=>"Sẵn sàng vận hành","CLEANING"=>"Cần vệ sinh","MAINTENANCE"=>"Đang bảo trì","OUT_OF_SERVICE"=>"Tạm ngừng vận hành",_=>"Cần người phụ trách kiểm tra"};
    public static string BlockKind(string value)=>value switch{"DEEP_CLEANING"=>"Vệ sinh chuyên sâu","REPAIR_MAINTENANCE"=>"Sửa chữa, bảo dưỡng","QUARANTINE_SANITIZATION"=>"Khử khuẩn khu cách ly","OUT_OF_SERVICE"=>"Ngừng vận hành có lịch",_=>value};
    public static string BlockState(string value)=>value switch{"SCHEDULED"=>"Đã lên lịch","IN_PROGRESS"=>"Đang thực hiện","COMPLETED"=>"Đã hoàn tất","CANCELLED"=>"Đã hủy",_=>value};
    public static string AmenityCategory(string value)=>value switch{"CLIMATE"=>"Môi trường & nhiệt độ","SAFETY"=>"An toàn","COMFORT"=>"Thoải mái","PREFERENCE"=>"Nhu cầu riêng",_=>value};
    public static string IconLabel(string value)=>value switch{"home"=>"Không gian nghỉ","paw"=>"Dành cho thú cưng","shield"=>"An toàn","heart"=>"Chăm sóc","sun"=>"Ánh sáng","snowflake"=>"Mát mẻ","leaf"=>"Thiên nhiên","check"=>"Dấu xác nhận","bed"=>"Giường nghỉ","camera"=>"Hình ảnh",_=>"Không chọn"};
}
