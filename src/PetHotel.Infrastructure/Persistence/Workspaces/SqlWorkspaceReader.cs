using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Pets;

namespace PetHotel.Infrastructure.Persistence.Workspaces;

public sealed class SqlWorkspaceReader(AppDbContext db,TimeProvider clock):IWorkspaceReader
{
    public async Task<WorkspaceSnapshot> Read(WorkspaceActor actor,int days=30,int page=1,CancellationToken ct=default)
    {
        var now=clock.GetUtcNow();days=days==7?7:30;page=Math.Clamp(page,1,1000);
        var empty=new WorkspaceSnapshot{Status=403,Role=actor.Role,CapturedAt=now,Days=days,Page=page};
        if(actor.UserId==Guid.Empty||actor.Role is not ("CUSTOMER" or "STAFF" or "ADMIN"))return empty;
        try
        {
            var user=await db.Users.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==actor.UserId,ct);
            if(user is null||user.AccountStatus!="ACTIVE"||user.SecurityStamp!=actor.Stamp||user.LockoutEnd>now)return empty;
            var roles=await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==actor.UserId select r.NormalizedName).ToArrayAsync(ct);
            if(roles.Length!=1||roles[0]!=actor.Role)return empty;
            var snapshot=empty with{Status=200,Name=user.FullName};
            if(actor.Role=="STAFF")return await Staff(actor,snapshot,ct);
            var users=db.Users.AsNoTracking();
            var owners=db.CustomerProfiles.AsNoTracking().Where(c=>users.Any(u=>u.Id==c.UserId&&u.AccountStatus=="ACTIVE"));
            var pets=db.Pets.AsNoTracking().Where(p=>owners.Any(c=>c.Id==p.CustomerId)&&p.IsActive);
            if(actor.Role=="CUSTOMER")
            {
                var owner=await db.CustomerProfiles.AsNoTracking().SingleOrDefaultAsync(c=>c.UserId==actor.UserId,ct);
                if(owner is null)return empty;
                pets=db.Pets.AsNoTracking().Where(p=>p.CustomerId==owner.Id&&p.IsActive);
                var contacts=await db.EmergencyContacts.CountAsync(c=>c.CustomerId==owner.Id&&c.IsActive,ct);
                var count=await pets.CountAsync(ct);
                var missing=await Missing(pets).CountAsync(ct);
                var items=await PetRows(pets.OrderBy(p=>p.Name).Take(8),includeAvatar:true).ToArrayAsync(ct);
                return snapshot with{Demo=await pets.AnyAsync(p=>p.MicrochipNumber!=null&&p.MicrochipNumber.StartsWith("UXDEMO-"),ct),Pets=items,Metrics=[new("pets","Bé đang đồng hành",count,"Hồ sơ thú cưng đang sử dụng","/Customer/Pets","paw"),new("contact","Liên hệ sẵn sàng",contacts,"Người có thể liên lạc khi cần","/Customer/Contacts","phone"),new("attention","Cần bổ sung liên hệ",missing,"Giúp MyPet kết nối nhanh hơn","/Customer/Pets","shield")]};
            }
            var active=users.Where(u=>u.AccountStatus=="ACTIVE");
            var roleRows=await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id join u in active on ur.UserId equals u.Id group u by r.NormalizedName into g select new{Role=g.Key,Count=g.Count()}).ToArrayAsync(ct);
            var start=DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime).AddDays(1-days);
            var startUtc=start.ToDateTime(TimeOnly.MinValue).AddHours(-7);
            var userDays=await active.Where(u=>u.CreatedAtUtc>=startUtc).GroupBy(u=>u.CreatedAtUtc.AddHours(7).Date).Select(g=>new{Day=g.Key,Count=g.Count()}).ToArrayAsync(ct);
            var petDays=await pets.Where(p=>p.CreatedAtUtc>=startUtc).GroupBy(p=>p.CreatedAtUtc.AddHours(7).Date).Select(g=>new{Day=g.Key,Count=g.Count()}).ToArrayAsync(ct);
            var points=Enumerable.Range(0,days).Select(i=>{var d=start.AddDays(i);return new WorkspacePoint(d,userDays.FirstOrDefault(x=>DateOnly.FromDateTime(x.Day)==d)?.Count??0,petDays.FirstOrDefault(x=>DateOnly.FromDateTime(x.Day)==d)?.Count??0);}).ToArray();
            var missingCount=await Missing(pets).CountAsync(ct);
            var petCount=await pets.CountAsync(ct);
            var userCount=await active.CountAsync(ct);
            var staying=await db.StayRecords.CountAsync(s=>s.CheckedOutAtUtc==null&&db.BookingPetItems.Any(i=>i.Id==s.BookingPetItemId&&pets.Any(p=>p.Id==i.PetId)),ct);
            var recent=await PetRows(pets.OrderBy(p=>p.Name).Take(8)).ToArrayAsync(ct);
            var audit=await (from a in db.AuditLogs.AsNoTracking() join u in users on a.ActorUserId equals u.Id orderby a.OccurredAtUtc descending select new{a.ActionCode,u.FullName,a.OccurredAtUtc}).Take(6).ToArrayAsync(ct);
            db.AuditLogs.Add(new AuditLog{ActorUserId=actor.UserId,ActorType="USER",ActorRoleSnapshot="ADMIN",ActionCode="WORKSPACE_OVERVIEW_VIEWED",EntityType="AdminWorkspace",EntityId=actor.UserId.ToString("D"),Summary="Viewed operational aggregates and bounded pet references.",Reason="Xem tổng quan quản trị",OccurredAtUtc=now.UtcDateTime,CorrelationId=actor.Correlation[..Math.Min(64,actor.Correlation.Length)]});
            await db.SaveChangesAsync(ct);
            return snapshot with{Demo=await users.AnyAsync(u=>u.NormalizedEmail!=null&&u.NormalizedEmail.StartsWith("MYPETUX-"),ct),Metrics=[new("people","Tài khoản hoạt động",userCount,"Khách hàng, đội ngũ và quản trị","/Admin/Users?Status=ACTIVE","users"),new("pets","Hồ sơ thú cưng",petCount,"Các bé đang được theo dõi","/Admin/Pets","paw"),new("care","Đang lưu trú",staying,"Kỳ chăm sóc chưa check-out","/Admin/Pets","home"),new("attention","Cần bổ sung liên hệ",missingCount,"Hồ sơ chưa có liên hệ ưu tiên hợp lệ","/Admin/Pets","shield")],Trend=points,Roles=roleRows.Select(r=>new WorkspaceRole(r.Role??"",r.Role=="ADMIN"?"Quản trị":r.Role=="STAFF"?"Nhân viên":"Khách hàng",r.Count)).ToArray(),Pets=recent,Activity=audit.Select(a=>new WorkspaceActivity(ActivityLabel(a.ActionCode),a.FullName,a.OccurredAtUtc)).ToArray()};
        }
        catch(Exception e) when(e is SqlException or DbUpdateException or TimeoutException){return empty with{Status=503};}
    }
    private IQueryable<Pet> Missing(IQueryable<Pet> pets)=>pets.Where(p=>p.PreferredEmergencyContactId==null||!db.EmergencyContacts.Any(c=>c.Id==p.PreferredEmergencyContactId&&c.CustomerId==p.CustomerId&&c.IsActive));
    private IQueryable<WorkspacePet> PetRows(IQueryable<Pet> pets,bool includeAvatar=false)=>pets.Select(p=>new WorkspacePet(p.Id,p.CustomerId,p.Name,p.Species,p.WeightKg,p.PreferredEmergencyContactId!=null&&db.EmergencyContacts.Any(c=>c.Id==p.PreferredEmergencyContactId&&c.CustomerId==p.CustomerId&&c.IsActive),db.BookingPetItems.Any(i=>i.PetId==p.Id&&db.StayRecords.Any(s=>s.BookingPetItemId==i.Id&&s.CheckedOutAtUtc==null)),null){AvatarMediaAssetId=includeAvatar?p.AvatarMediaAssetId:null});
    private async Task<WorkspaceSnapshot> Staff(WorkspaceActor actor,WorkspaceSnapshot snapshot,CancellationToken ct)
    {
        // All discovery paths are scoped by the authenticated account. Opening a
        // card still rechecks the work reference in SqlPetService before disclosure.
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var bookingQuery=from b in db.Bookings.AsNoTracking() join i in db.BookingPetItems on b.Id equals i.BookingId join p in db.Pets on i.PetId equals p.Id where (b.ResponsibleStaffUserId??b.ReviewedByUserId)==actor.UserId&&(b.BookingStatus=="CONFIRMED"||b.BookingStatus=="CHECKED_IN")&&p.IsActive select new AssignedPetWork{PetId=p.Id,PetName=p.Name,Species=p.Species,PetCode=p.PetCode,Kind="BOOKING",WorkId=b.Id,CreatedAtUtc=b.SubmittedAtUtc};
        var stayQuery=from s in db.StayRecords.AsNoTracking() join i in db.BookingPetItems on s.BookingPetItemId equals i.Id join p in db.Pets on i.PetId equals p.Id where s.CheckedInByUserId==actor.UserId&&s.CheckedOutAtUtc==null&&p.IsActive select new AssignedPetWork{PetId=p.Id,PetName=p.Name,Species=p.Species,PetCode=p.PetCode,Kind="STAY",WorkId=s.Id,CreatedAtUtc=s.CheckedInAtUtc};
        var supportQuery=from s in db.SupportRequests.AsNoTracking() join p in db.Pets on s.CustomerId equals p.CustomerId where !s.TicketCode.StartsWith("HLP-")&&s.AssignedStaffUserId==actor.UserId&&(s.Status=="OPEN"||s.Status=="IN_PROGRESS")&&p.IsActive select new AssignedPetWork{PetId=p.Id,PetName=p.Name,Species=p.Species,PetCode=p.PetCode,Kind="SUPPORT",WorkId=s.Id,CreatedAtUtc=s.CreatedAtUtc};
        var allIds=bookingQuery.Select(w=>w.PetId).Union(stayQuery.Select(w=>w.PetId)).Union(supportQuery.Select(w=>w.PetId));
        var total=await allIds.CountAsync(ct);
        snapshot=snapshot with{Page=Math.Min(snapshot.Page,Math.Max(1,(total+23)/24))};
        var pageIds=await allIds.OrderBy(id=>id).Skip((snapshot.Page-1)*24).Take(24).ToArrayAsync(ct);
        var staysCount=await stayQuery.Select(w=>w.PetId).Distinct().CountAsync(ct);
        var supportCount=await supportQuery.Select(w=>w.PetId).Distinct().CountAsync(ct);
        var bookings=await bookingQuery.Where(w=>pageIds.Contains(w.PetId)).ToArrayAsync(ct);
        var stays=await stayQuery.Where(w=>pageIds.Contains(w.PetId)).ToArrayAsync(ct);
        var support=await supportQuery.Where(w=>pageIds.Contains(w.PetId)).ToArrayAsync(ct);
        var pictured = (await SqlPetMediaService.VisiblePetPhotos(db).AsNoTracking()
            .Where(photo => pageIds.Contains(photo.PetId)).Select(photo => photo.PetId).Distinct().ToArrayAsync(ct))
            .ToHashSet();
        var work=stays.Concat(bookings).Concat(support).GroupBy(x=>x.PetId).Select(g=>g.First()).OrderBy(x=>x.Kind=="STAY"?0:x.Kind=="BOOKING"?1:2).ThenBy(x=>x.PetName).ThenBy(x=>x.PetId).Take(24)
            .Select(item => item with { HasPortrait = pictured.Contains(item.PetId) }).ToArray();
        var demo=await db.Pets.AnyAsync(p=>pageIds.Contains(p.Id)&&p.MicrochipNumber!=null&&p.MicrochipNumber.StartsWith("UXDEMO-"),ct);
        db.AuditLogs.Add(new AuditLog{ActorUserId=actor.UserId,ActorType="USER",ActorRoleSnapshot="STAFF",ActionCode="PET_ASSIGNED_WORK_LIST_VIEWED",EntityType="StaffWorkspace",EntityId=actor.UserId.ToString("D"),Summary="Viewed pet work references assigned to the current account.",Reason="Điều phối công việc được giao",OccurredAtUtc=clock.GetUtcNow().UtcDateTime,CorrelationId=actor.Correlation[..Math.Min(64,actor.Correlation.Length)]});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return snapshot with{Work=work,TotalWork=total,Demo=demo,Metrics=[new("work","Bé trong công việc của bạn",total,"Chỉ hiện các phân công còn hiệu lực","/Staff/Pets/Assigned","paw"),new("stays","Đang chăm sóc",staysCount,"Theo kỳ lưu trú được giao","/Staff/Pets/Assigned","home"),new("support","Cần hỗ trợ",supportCount,"Yêu cầu đang mở hoặc xử lý","/Staff/Pets/Assigned","heart")]};
    }
    private static string ActivityLabel(string action)=>action switch
    {
        "PET_CREATED"=>"Thêm hồ sơ thú cưng","PET_UPDATED"=>"Cập nhật hồ sơ thú cưng","CONTACT_CREATED"=>"Thêm người liên hệ","CONTACT_PHONE_CORRECTED"=>"Cập nhật số liên hệ","AUTH_LOGIN_SUCCEEDED" or "AUTH_LOGIN_SUCCESS"=>"Đăng nhập tài khoản","PET_ASSIGNED_WORK_LIST_VIEWED"=>"Mở công việc được giao",_=>"Cập nhật trong không gian MyPet"
    };
}
