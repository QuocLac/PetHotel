namespace PetHotel.Infrastructure.Application.Workspaces;

public sealed record WorkspaceActor(Guid UserId,string Stamp,string Role,string Correlation);
public sealed record WorkspaceMetric(string Key,string Label,int Value,string Detail,string Href,string Icon);
public sealed record WorkspacePoint(DateOnly Date,int Users,int Pets);
public sealed record WorkspaceRole(string Role,string Label,int Count);
public sealed record WorkspacePet(Guid Id,Guid OwnerId,string Name,string Species,decimal Weight,bool ContactReady,bool Staying,string? OwnerName=null)
{
    public Guid? AvatarMediaAssetId {get;init;}
}
public sealed record AssignedPetWork(Guid PetId,string PetName,string Species,string PetCode,string Kind,Guid WorkId,DateTime CreatedAtUtc)
{
    public AssignedPetWork():this(Guid.Empty,"","","","",Guid.Empty,default){}
    public bool HasPortrait {get;init;}
    public string Label=>Kind switch{"STAY"=>"Đang chăm sóc","BOOKING"=>"Chuẩn bị đón bé",_=>"Hỗ trợ được giao"};
    public string Reason=>"Xem hồ sơ từ "+Label.ToLowerInvariant();
}
public sealed record WorkspaceActivity(string Label,string Actor,DateTime AtUtc);
public sealed record WorkspaceSnapshot
{
    public int Status {get;init;}=200;
    public string Name {get;init;}="Bạn";
    public string Role {get;init;}="";
    public DateTimeOffset CapturedAt {get;init;}
    public int Days {get;init;}=30;
    public int Page {get;init;}=1;
    public int TotalWork {get;init;}
    public bool Demo {get;init;}
    public bool Preview {get;init;}
    public IReadOnlyList<WorkspaceMetric> Metrics {get;init;}=[];
    public IReadOnlyList<WorkspacePoint> Trend {get;init;}=[];
    public IReadOnlyList<WorkspaceRole> Roles {get;init;}=[];
    public IReadOnlyList<WorkspacePet> Pets {get;init;}=[];
    public IReadOnlyList<AssignedPetWork> Work {get;init;}=[];
    public IReadOnlyList<WorkspaceActivity> Activity {get;init;}=[];
}
public interface IWorkspaceReader
{
    Task<WorkspaceSnapshot> Read(WorkspaceActor actor,int days=30,int page=1,CancellationToken ct=default);
}
