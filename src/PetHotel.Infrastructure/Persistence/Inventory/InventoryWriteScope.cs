using System.Data;
using System.Data.SqlTypes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;
namespace PetHotel.Infrastructure.Persistence.Inventory;

public sealed class InventoryWriteScope(IServiceScopeFactory scopes,TimeProvider time,IInventoryCommitObserver observer,ILogger<InventoryWriteScope> log)
{
    public static string Rv(byte[] value)=>Convert.ToBase64String(value);
    public static string Digest(object value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    public async Task<bool> Authorized(AppDbContext db,InventoryActor actor,bool write,CancellationToken ct)
    {
        if(actor.Id==Guid.Empty||actor.Role is not ("ADMIN" or "STAFF"))return false;
        var user=write?await db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH (UPDLOCK) WHERE Id={actor.Id}").SingleOrDefaultAsync(ct):await db.Users.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==actor.Id,ct);
        if(user is null||user.AccountStatus!="ACTIVE"||user.LockoutEnd>time.GetUtcNow()||user.SecurityStamp is null||!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(user.SecurityStamp),Encoding.UTF8.GetBytes(actor.Stamp)))return false;
        var roles=await(from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==actor.Id select r.NormalizedName).ToListAsync(ct);
        return roles.Count==1&&roles[0]==actor.Role&&(actor.Role!="STAFF"||await db.StaffProfiles.AnyAsync(x=>x.UserId==actor.Id&&x.IsActiveDuty,ct));
    }
    public async Task<string> Version(AppDbContext db,Guid root,bool locked,CancellationToken ct)
    {
        if(root!=Guid.Empty)
        {
            var roomTypeId=await db.Rooms.AsNoTracking().Where(x=>x.Id==root).Select(x=>(Guid?)x.RoomTypeId).SingleOrDefaultAsync(ct);
            var typeId=roomTypeId??root;
            var type=locked?await db.RoomTypes.FromSqlInterpolated($"SELECT * FROM dbo.RoomType WITH (UPDLOCK) WHERE Id={typeId}").SingleOrDefaultAsync(ct):await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==typeId,ct);
            if(roomTypeId is not null)
            {
                var room=locked?await db.Rooms.FromSqlInterpolated($"SELECT * FROM dbo.Room WITH (UPDLOCK) WHERE Id={root}").SingleAsync(ct):await db.Rooms.AsNoTracking().SingleAsync(x=>x.Id==root,ct);
                return Rv(room.RowVersion);
            }
            if(type is not null)return Rv(type.RowVersion);
        }
        // Global catalogs have no rowversion: audit identity defeats ABA at a frozen clock.
        var amenities=await db.Amenities.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(ct);
        var surcharges=await db.SurchargeRules.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(ct);
        var revision=await db.AuditLogs.Where(x=>x.ActionCode=="INV_AMENITY_CHANGED"||x.ActionCode.StartsWith("PRICE_SURCHARGE_")).MaxAsync(x=>(long?)x.Id,ct)??0;
        return Digest(new{revision,amenities,surcharges});
    }
    public async Task<InventoryForm> Form(InventoryActor actor,string action,Guid root,CancellationToken ct,string? expectedVersion=null)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if(actor.Role!="ADMIN"||!await Authorized(db,actor,false,ct))throw new UnauthorizedAccessException();
        var version=await Version(db,root,false,ct);
        if(expectedVersion is not null&&version!=expectedVersion)throw new IOException("CATALOG_CHANGED");
        // Trusted application contract. MVC protects this envelope before rendering and
        // authenticates it before dispatch; Infrastructure has no Web/DP dependency.
        return new(JsonSerializer.Serialize(new InventoryIntent(Guid.NewGuid(),actor.Id,action,root,version,time.GetUtcNow().AddHours(2))),version);
    }
    public void Touch(AppDbContext db,RoomType type){type.UpdatedAtUtc=time.GetUtcNow().UtcDateTime;db.Entry(type).Property(x=>x.UpdatedAtUtc).IsModified=true;}
    public void Touch(AppDbContext db,Room room){room.UpdatedAtUtc=time.GetUtcNow().UtcDateTime;db.Entry(room).Property(x=>x.UpdatedAtUtc).IsModified=true;}
    public Task Point(string point,CancellationToken ct)=>observer.Observe(point,ct);
    public async Task<InventoryResult> Write(InventoryActor actor,string action,Guid root,string token,object payload,string entity,string? reason,
        Func<AppDbContext,CancellationToken,Task<InventoryResult>> apply,CancellationToken ct,Func<AppDbContext,CancellationToken,Task<Guid[]>>? relatedTypes=null)
    {
        InventoryIntent intent;
        try{intent=JsonSerializer.Deserialize<InventoryIntent>(token)??throw new CryptographicException();}
        catch(Exception e)when(e is CryptographicException or JsonException or ArgumentException){return new(400,"Biểu mẫu không hợp lệ.");}
        if(intent.ActorId!=actor.Id||intent.Action!=action||intent.RootId!=root)return new(400,"Biểu mẫu không đúng thao tác.");
        if(intent.Expires<=time.GetUtcNow())return new(409,"Biểu mẫu đã hết hạn. Hãy tải lại và kiểm tra dữ liệu.");
        var correlation=intent.OperationId.ToString("N")+":"+Digest(new{root,intent.Version,payload})[..31];
        for(var attempt=0;attempt<3;attempt++)
        {
            await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();var committing=false;
            try
            {
                await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
                await observer.Observe("BeforeLocks",ct);
                var locks=scope.ServiceProvider.GetRequiredService<IApplicationLockManager>();
                var acquired=await locks.AcquireMultipleAsync([ApplicationLockResource.Inventory,ApplicationLockResource.AdminInvariant],cancellationToken:ct);
                if(!acquired.IsAcquired){if(acquired.ReturnCode==-3&&attempt<2)continue;return new(acquired.HttpStatusCode??500,acquired.ErrorCode??"LOCK_CONTRACT_ERROR");}
                if(actor.Role!="ADMIN"||!await Authorized(db,actor,true,ct))return new(403,"Phiên quản trị không còn hợp lệ.");
                var prefix=intent.OperationId.ToString("N")+":";
                var prior=await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor.Id&&x.ActionCode==action&&x.CorrelationId!=null&&x.CorrelationId.StartsWith(prefix),ct);
                if(prior is not null)return prior.CorrelationId==correlation?new(303,"Thao tác đã được ghi nhận.",Guid.TryParse(prior.EntityId,out var replayId)?replayId:null):new(409,"Mã thao tác đã được dùng với nội dung khác.");
                var parentIds=new HashSet<Guid>();
                if(root!=Guid.Empty){var parent=await db.Rooms.AsNoTracking().Where(x=>x.Id==root).Select(x=>(Guid?)x.RoomTypeId).SingleOrDefaultAsync(ct);if(parent is {} id)parentIds.Add(id);else if(await db.RoomTypes.AnyAsync(x=>x.Id==root,ct))parentIds.Add(root);}
                if(relatedTypes is not null)parentIds.UnionWith(await relatedTypes(db,ct));
                foreach(var parent in parentIds.OrderBy(x=>new SqlGuid(x)))await db.RoomTypes.FromSqlInterpolated($"SELECT * FROM dbo.RoomType WITH (UPDLOCK) WHERE Id={parent}").SingleOrDefaultAsync(ct);
                if(await Version(db,root,true,ct)!=intent.Version)return new(409,"Dữ liệu đã thay đổi. Hãy tải lại trước khi lưu.");
                var result=await apply(db,ct);if(!result.Success)return result;
                db.ChangeTracker.DetectChanges();
                if(!db.ChangeTracker.Entries().Any(x=>x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))return result;
                await db.SaveChangesAsync(ct);await observer.Observe("AfterFlush",ct);
                db.AuditLogs.Add(new AuditLog{OccurredAtUtc=time.GetUtcNow().UtcDateTime,ActorUserId=actor.Id,ActorType="USER",ActorRoleSnapshot="ADMIN",ActionCode=action,EntityType=entity,EntityId=(result.Id??root).ToString("D"),Summary="Thay đổi cấu hình khách sạn: "+action,Reason=string.IsNullOrWhiteSpace(reason)?null:reason,CorrelationId=correlation,IpAddressHash=actor.IpHash,IpHashKeyVersion=actor.IpKey});
                await observer.Observe("BeforeAudit",ct);await db.SaveChangesAsync(ct);await observer.Observe("BeforeCommit",ct);
                ct.ThrowIfCancellationRequested();committing=true;await tx.CommitAsync(CancellationToken.None);await observer.Observe("AfterCommit",CancellationToken.None);return result;
            }
            catch(DbUpdateConcurrencyException)when(!committing){return new(409,"Dữ liệu đã thay đổi. Hãy tải lại.");}
            catch(Exception e)when(!committing&&(e is SqlException{Number:1205}||e.InnerException is SqlException{Number:1205})){if(attempt==2)return new(503,"LOCK_DEADLOCK_EXHAUSTED");}
            catch(Exception e)when(!committing&&(e is SqlException{Number:2601 or 2627}||e.InnerException is SqlException{Number:2601 or 2627})){return new(409,"Mã hoặc đường dẫn đã được sử dụng.");}
            catch(OperationCanceledException)when(!committing){return new(499,"Yêu cầu đã hủy.");}
            catch(Exception e)when(e is SqlException or DbUpdateException or IOException or TimeoutException or OperationCanceledException)
            {
                var number=(e as SqlException??e.InnerException as SqlException)?.Number;
                log.LogWarning("G01 {Action} failed ({ErrorType}, SQL {Number}); commit attempted: {CommitAttempted}.",action,e.GetType().Name,number,committing);
                return new(503,committing?"Chưa xác nhận được kết quả. Hãy tải lại trước khi gửi lại.":"Tạm thời chưa thể xử lý. Hãy tải lại dữ liệu.",CommitUnknown:committing);
            }
            finally{db.ChangeTracker.Clear();}
        }
        return new(503,"LOCK_DEADLOCK_EXHAUSTED");
    }
}
