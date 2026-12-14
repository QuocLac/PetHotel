using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Locking;
namespace PetHotel.Infrastructure.Persistence.Admin;

public sealed class SqlAdminService(IServiceScopeFactory scopes) : IAdminService
{
    private static bool Same(string? a, string? b) => !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
    private static async Task<bool> Fresh(AppDbContext db, AdminActor actor, CancellationToken ct, bool locked = false)
    {
        var users=locked?db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK) WHERE Id={actor.Id}"):db.Users.AsQueryable();
        var stamp = await users.AsNoTracking().Where(u => u.Id == actor.Id && u.AccountStatus == "ACTIVE").Select(u => u.SecurityStamp).SingleOrDefaultAsync(ct);
        var roles = await (from r in db.Roles join ur in db.UserRoles on r.Id equals ur.RoleId where ur.UserId == actor.Id select r.NormalizedName).ToListAsync(ct);
        return Same(stamp, actor.Stamp) && roles.Count == 1 && roles[0] == "ADMIN";
    }
    public async Task<bool> IsAdmin(AdminActor actor, CancellationToken ct = default)
    { await using var scope = scopes.CreateAsyncScope(); return await Fresh(scope.ServiceProvider.GetRequiredService<AppDbContext>(), actor, ct); }
    private static async Task Authorized(AppDbContext db, AdminActor actor, CancellationToken ct)
    { if (!await Fresh(db, actor, ct)) throw new AdminDeniedException(); }
    private static string Version(ApplicationUser u, StaffProfile? p) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{u.Id:D}|{u.ConcurrencyStamp}|{p?.UpdatedAtUtc.Ticks}|{p?.StaffCode}")));
    private static async Task<AdminUser> Map(AppDbContext db, ApplicationUser u, CancellationToken ct)
    {
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == u.Id select r.Name).ToListAsync(ct);
        var p = await db.StaffProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == u.Id, ct);
        return new(u.Id,u.FullName,u.Email!,u.PhoneNumber,roles.Count==1?roles[0]!:"INVALID",u.AccountStatus,u.CreatedAtUtc,u.LastLoginAtUtc,u.LockoutEnd,u.AccessFailedCount,u.DeactivatedAtUtc,p?.Id,p?.StaffCode,p?.JobTitle,p?.IsActiveDuty,p?.HiredDate,p?.CreatedByUserId,await db.CustomerProfiles.AnyAsync(x=>x.UserId==u.Id,ct),Version(u,p),u.AvatarStorageKey is not null);
    }
    public async Task<PageData<AdminUser>> Users(AdminActor actor, UserSearch search, CancellationToken ct = default)
    {
        if (!AdminRules.ValidSearch(search)) throw new ArgumentException("Bộ lọc hoặc phân trang chưa hợp lệ.");
        await using var scope=scopes.CreateAsyncScope(); var db=scope.ServiceProvider.GetRequiredService<AppDbContext>(); await Authorized(db,actor,ct);
        var q=db.Users.AsNoTracking().AsQueryable(); var term=search.Q?.Trim();
        if(!string.IsNullOrEmpty(term))q=q.Where(u=>u.Email!.Contains(term)||u.FullName.Contains(term)||db.StaffProfiles.Any(p=>p.UserId==u.Id&&p.StaffCode.Contains(term)));
        if(!string.IsNullOrEmpty(search.Status))q=q.Where(u=>u.AccountStatus==search.Status);
        if(!string.IsNullOrEmpty(search.Role))q=q.Where(u=>db.UserRoles.Any(ur=>ur.UserId==u.Id&&db.Roles.Any(r=>r.Id==ur.RoleId&&r.Name==search.Role)));
        var total=await q.CountAsync(ct); var users=await q.OrderByDescending(u=>u.CreatedAtUtc).ThenByDescending(u=>u.Id).Skip((search.Page-1)*search.PageSize).Take(search.PageSize).ToListAsync(ct);
        var rows=new List<AdminUser>(); foreach(var user in users)rows.Add(await Map(db,user,ct)); return new(rows,total,search.Page,search.PageSize);
    }
    public async Task<AdminUser?> Detail(AdminActor actor, Guid id, CancellationToken ct = default)
    { await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Authorized(db,actor,ct);var u=await db.Users.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==id,ct);return u is null?null:await Map(db,u,ct); }
    public async Task<PageData<AdminAudit>> Audits(AdminActor actor, AuditSearch s, CancellationToken ct = default)
    {
        if(s.Page<1||s.Page>1000000||s.PageSize is <1 or >100||s.FromUtc>s.ToUtc||(s.ActionCode?.Length??0)>100||(s.EntityType?.Length??0)>100||(s.EntityId?.Length??0)>100||(s.ActorEmail?.Length??0)>254)throw new ArgumentException("Khoảng thời gian hoặc bộ lọc chưa hợp lệ.");
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await Authorized(db,actor,ct);var q=db.AuditLogs.AsNoTracking().AsQueryable();
        if(s.FromUtc is {} from)q=q.Where(x=>x.OccurredAtUtc>=from); if(s.ToUtc is {} to)q=q.Where(x=>x.OccurredAtUtc<=to);
        if(!string.IsNullOrEmpty(s.ActionCode))q=q.Where(x=>x.ActionCode==s.ActionCode);if(!string.IsNullOrEmpty(s.EntityType))q=q.Where(x=>x.EntityType==s.EntityType);
        if(s.ActorUserId is {} actorId)q=q.Where(x=>x.ActorUserId==actorId);if(!string.IsNullOrEmpty(s.ActorEmail)){var email=Credentials.Email(s.ActorEmail);if(email is null)throw new ArgumentException("Email người thao tác chưa hợp lệ.");q=q.Where(x=>db.Users.Any(u=>u.Id==x.ActorUserId&&u.NormalizedEmail==email));}
        if(!string.IsNullOrEmpty(s.EntityId))q=q.Where(x=>x.EntityId==s.EntityId);var total=await q.CountAsync(ct);
        var rows=await q.OrderByDescending(x=>x.OccurredAtUtc).ThenByDescending(x=>x.Id).Skip((s.Page-1)*s.PageSize).Take(s.PageSize).Select(x=>new AdminAudit(x.Id,x.OccurredAtUtc,x.ActorUserId,x.ActorRoleSnapshot,x.ActionCode,x.EntityType,x.EntityId,x.Summary,x.Reason,x.CorrelationId)).ToListAsync(ct);return new(rows,total,s.Page,s.PageSize);
    }
    public Task<AdminResult> Create(AdminActor actor, StaffCreation input, CancellationToken ct=default) =>
        AdminRules.Validate(input) is {} error?Task.FromResult(new AdminResult(422,error)):Execute(actor,input,null,ct);
    public Task<AdminResult> Mutate(AdminActor actor, AdminMutation input, CancellationToken ct=default)
    {
        if(input.Action is not ("Lock" or "Unlock" or "Deactivate" or "ChangeRole" or "UpdateStaffProfile"))return Task.FromResult(new AdminResult(422,"Thao tác chưa hợp lệ."));
        if(input.Action=="UpdateStaffProfile"?(input.Reason?.Trim().Length>500||input.JobTitle?.Trim().Length>100):!AdminRules.Reason(input.Reason))return Task.FromResult(new AdminResult(422,"Vui lòng kiểm tra chức danh hoặc lý do (10–500 ký tự cho thao tác bảo mật)."));
        if(input.Action=="ChangeRole"&&!AdminRules.Internal(input.NewRole))return Task.FromResult(new AdminResult(422,"Vai trò nội bộ chưa hợp lệ."));
        return Execute(actor,null,input,ct);
    }
    private static bool SqlError(Exception e,int number)=>e is SqlException s&&s.Number==number||e.InnerException is {} inner&&SqlError(inner,number);
    private async Task<AdminResult> Execute(AdminActor actor,StaffCreation? create,AdminMutation? change,CancellationToken ct)
    {
        if(ct.IsCancellationRequested)return new(499,"Yêu cầu đã hủy.");
        var operation=Guid.NewGuid();
        for(var attempt=0;attempt<3;attempt++)
        {
            await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();var locks=scope.ServiceProvider.GetRequiredService<IApplicationLockManager>();
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
            try
            {
                var acquired=await locks.AcquireAsync(ApplicationLockResource.AdminInvariant,cancellationToken:ct);
                if(!acquired.IsAcquired){if(acquired.ReturnCode==-3&&attempt<2)continue;return new(acquired.ReturnCode switch{-2=>499,-1 or -3=>503,_=>500},"Không thể lấy khóa quản trị. Vui lòng thử lại.");}
                if(!await Fresh(db,actor,ct,true)){await tx.RollbackAsync(ct);await AdminDenialAudit.Record(scopes,actor,ct);return new(403,"Phiên quản trị không còn hợp lệ. Vui lòng đăng nhập lại.");}
                var now=scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
                ApplicationUser user;StaffProfile? profile;string action,entity,summary;
                if(create is not null)
                {
                    var email=Credentials.Email(create.Email)!;
                    if(await db.Users.AnyAsync(u=>u.NormalizedEmail==email,ct))return new(409,"Email đã được sử dụng.");
                    var role=await db.Roles.SingleAsync(r=>r.NormalizedName==create.Role,ct);
                    user=new(){Id=operation,UserName=create.Email!.Trim(),NormalizedUserName=email,Email=create.Email.Trim(),NormalizedEmail=email,FullName=create.FullName!.Trim(),PhoneNumber=create.PhoneNumber?.Trim(),AccountStatus="ACTIVE",SecurityStamp=Guid.NewGuid().ToString("N"),ConcurrencyStamp=Guid.NewGuid().ToString("N"),LockoutEnabled=true,CreatedAtUtc=now,UpdatedAtUtc=now};
                    user.PasswordHash=scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>().HashPassword(user,create.InitialPassword!);
                    profile=new(){Id=Guid.NewGuid(),UserId=user.Id,JobTitle=create.JobTitle?.Trim(),HiredDate=create.HiredDate,CreatedByUserId=actor.Id,IsActiveDuty=true,CreatedAtUtc=now,UpdatedAtUtc=now};
                    db.Users.Add(user);db.UserRoles.Add(new IdentityUserRole<Guid>{UserId=user.Id,RoleId=role.Id});db.StaffProfiles.Add(profile);
                    action="ADM_USER_CREATED";entity="ApplicationUser";summary="Created internal account with role "+create.Role;
                }
                else
                {
                    var input=change!;
                    var target=await db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK) WHERE Id={input.TargetId}").SingleOrDefaultAsync(ct);
                    if(target is null)return new(404,"Không tìm thấy tài khoản.");user=target;
                    var roles=await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==user.Id select r).AsNoTracking().ToListAsync(ct);
                    if(roles.Count!=1)return new(409,"Tài khoản cần đúng một vai trò.");var oldRole=roles[0].Name!;
                    profile=await db.StaffProfiles.SingleOrDefaultAsync(p=>p.UserId==user.Id,ct);
                    if(user.AccountStatus=="DEACTIVATED")return new(409,"Tài khoản đã vô hiệu hóa và chỉ được xem.");
                    if(input.ExpectedVersion is {} expected&&!Same(expected,Version(user,profile)))return new(409,"Dữ liệu đã thay đổi. Vui lòng tải lại.");
                    if(actor.Id==user.Id&&input.Action is "Lock" or "Deactivate" or "ChangeRole")return new(409,"Bạn không thể tự khóa, vô hiệu hóa hoặc thay đổi vai trò của mình.");
                    var activeAdmins=await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where u.AccountStatus=="ACTIVE"&&r.NormalizedName=="ADMIN" select u.Id).CountAsync(ct);
                    if(!AdminRules.LastAdmin(oldRole,user.AccountStatus,activeAdmins,input.Action,input.NewRole))return new(409,"Thao tác phải bảo đảm còn ít nhất một quản trị viên đang hoạt động.");
                    entity="ApplicationUser";summary=input.Action+": "+user.AccountStatus+" / "+oldRole;
                    switch(input.Action)
                    {
                        case "Lock":if(user.AccountStatus!="ACTIVE")return new(409,"Chỉ khóa tài khoản đang hoạt động.");user.AccountStatus="LOCKED";action="ADM_ACCOUNT_LOCKED";break;
                        case "Unlock":if(user.AccountStatus!="LOCKED"&&!(user.AccountStatus=="ACTIVE"&&user.LockoutEnd>now))return new(409,"Tài khoản không có khóa cần mở.");user.AccountStatus="ACTIVE";user.LockoutEnd=null;user.AccessFailedCount=0;action="ADM_ACCOUNT_UNLOCKED";break;
                        case "Deactivate":user.AccountStatus="DEACTIVATED";user.DeactivatedAtUtc=now;if(profile is not null){profile.IsActiveDuty=false;profile.UpdatedAtUtc=now;}action="ADM_ACCOUNT_DEACTIVATED";break;
                        case "ChangeRole":
                            if(!AdminRules.Internal(oldRole)||oldRole==input.NewRole)return new(409,"Chỉ chuyển đổi giữa STAFF và ADMIN, không đổi CUSTOMER.");
                            var old=await db.UserRoles.SingleAsync(x=>x.UserId==user.Id,ct);db.UserRoles.Remove(old);await db.SaveChangesAsync(ct);
                            var newRole=await db.Roles.SingleAsync(r=>r.NormalizedName==input.NewRole,ct);db.UserRoles.Add(new IdentityUserRole<Guid>{UserId=user.Id,RoleId=newRole.Id});action="ADM_ROLE_CHANGED";summary=oldRole+" -> "+input.NewRole;break;
                        default:
                            if(!AdminRules.Internal(oldRole)||profile is null)return new(409,"Không có hồ sơ nhân viên để cập nhật.");
                            if(profile.JobTitle==input.JobTitle?.Trim()&&profile.IsActiveDuty==input.IsActiveDuty)return new(409,"Không có thay đổi cần lưu.");
                            profile.JobTitle=input.JobTitle?.Trim();profile.IsActiveDuty=input.IsActiveDuty;profile.UpdatedAtUtc=now;action="ADM_STAFF_PROFILE_UPDATED";entity="StaffProfile";summary="Updated JobTitle and IsActiveDuty";break;
                    }
                    user.SecurityStamp=Guid.NewGuid().ToString("N");user.ConcurrencyStamp=Guid.NewGuid().ToString("N");user.UpdatedAtUtc=now;
                }
                var fingerprint=scope.ServiceProvider.GetRequiredService<AuthFingerprint>();
                db.AuditLogs.Add(new AuditLog{OccurredAtUtc=now,ActorUserId=actor.Id,ActorType="USER",ActorRoleSnapshot="ADMIN",ActionCode=action,EntityType=entity,EntityId=(entity=="StaffProfile"?profile!.Id:user.Id).ToString("D"),Summary=summary,Reason=string.IsNullOrWhiteSpace(change?.Reason)?null:change.Reason.Trim(),CorrelationId=actor.Correlation.Length>64?actor.Correlation[..64]:actor.Correlation,IpAddressHash=fingerprint.Hash(actor.Ip),IpHashKeyVersion=fingerprint.Version});
                await db.SaveChangesAsync(ct);
                if(await db.UserRoles.CountAsync(x=>x.UserId==user.Id,ct)!=1)throw new InvalidOperationException("Exactly-one role invariant");
                await tx.CommitAsync(ct);return new(303,"Đã lưu thay đổi và ghi nhật ký kiểm toán. Phiên cũ của tài khoản được cập nhật đã thu hồi.",user.Id);
            }
            catch(Exception e)when(SqlError(e,2601)||SqlError(e,2627)){return new(409,"Email hoặc mã nhân viên đã được sử dụng.");}
            catch(Exception e)when(SqlError(e,1205)){if(attempt==2)return new(503,"Xung đột giao dịch. Vui lòng thử lại.");}
            catch(OperationCanceledException){return new(499,"Yêu cầu đã hủy.");}
            catch(DbUpdateConcurrencyException){return new(409,"Dữ liệu đã thay đổi. Vui lòng tải lại.");}
        }
        return new(503,"Không thể hoàn tất giao dịch.");
    }
}
