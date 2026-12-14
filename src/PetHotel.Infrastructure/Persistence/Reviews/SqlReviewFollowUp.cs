using System.Data;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Persistence.Support;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;
namespace PetHotel.Infrastructure.Persistence.Reviews;

public sealed record ReviewReportItem(Guid Id,int Revision,string Category,string Reason,string Status,string? Resolution,DateTime CreatedAtUtc);
public sealed record ReviewTicketItem(Guid Id,string Code,string Status,bool Linked);
public sealed record SupportReviewContext(string Kind,Guid SourceId,byte Rating,string Status,bool Withdrawn);
public sealed class SqlReviewFollowUp(AppDbContext db,SqlReviewAccess access,SqlReviewEligibilityReader eligibility,TimeProvider clock,IApplicationLockManager locks)
{
    private async Task<IReviewRoot?> Root(ReviewSource source,Guid sourceId,CancellationToken ct)
    {
        if(source==ReviewSource.Spa)return await db.GroomingReviews.AsNoTracking().SingleOrDefaultAsync(r=>r.AppointmentId==sourceId,ct);
        if(source==ReviewSource.Stay)return await db.StayReviews.AsNoTracking().SingleOrDefaultAsync(r=>r.BookingId==sourceId,ct);
        return null;
    }
    private IQueryable<ReviewRevision> Revisions(ReviewSource source,Guid rootId)=>db.ReviewRevisions.AsNoTracking().Where(r=>source==ReviewSource.Spa?r.GroomingReviewId==rootId:r.StayReviewId==rootId);
    public async Task<ReviewLifecycleResult> Report(Guid staff,ReviewSource source,Guid sourceId,int version,ReviewViolation category,string? reason,CancellationToken ct)
    {
        var clean=SupportRules.Clean(reason,true);
        if(sourceId==Guid.Empty||!Enum.IsDefined(category)||clean.Length is <10 or >500||version<1)return new(422,"Chọn loại vi phạm và mô tả từ 10–500 ký tự.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
        var locked=await locks.AcquireMultipleAsync([ApplicationLockResource.AdminInvariant,ApplicationLockResource.ForReview(sourceId,source==ReviewSource.Spa)],cancellationToken:ct);
        if(!locked.IsAcquired)return new(locked.HttpStatusCode??503,"Vui lòng thử lại.");
        if(!await access.Responder(staff,ct))return new(403,"Không có quyền báo cáo.");
        var root=await Root(source,sourceId,ct);
        if(root is null||root.WithdrawnAtUtc.HasValue||root.ModerationStatus!=PublicStatus)return new(404,"Không tìm thấy đánh giá công khai.");
        if(root.PublishedRevisionNumber!=version)return new(409,"Phiên bản đã thay đổi.");
        var revision=await Revisions(source,root.Id).SingleOrDefaultAsync(r=>r.RevisionNumber==version,ct);
        if(revision?.ModerationStatus!=PublicStatus)return new(409,"Không tìm thấy phiên bản công khai.");
        if(await db.ReviewReports.AnyAsync(r=>r.ReviewRevisionId==revision.Id&&r.ReporterUserId==staff,ct))return new(200,"Bạn đã báo cáo phiên bản này.");
        db.ReviewReports.Add(new(){ReviewRevisionId=revision.Id,ReporterUserId=staff,Category=category.ToString(),Reason=clean,CreatedAtUtc=clock.GetUtcNow().UtcDateTime});
        Audit(staff,"STAFF",root.Id,source,"REVIEW_REPORTED","Báo cáo vi phạm; không tự động ẩn.");
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(200,"Đã chuyển báo cáo cho Admin. Đánh giá vẫn giữ trạng thái công khai.");
    }
    public async Task<ReviewLifecycleResult> Resolve(Guid admin,ReviewSource source,Guid sourceId,Guid reportId,bool dismissed,string? reason,CancellationToken ct)
    {
        var clean=SupportRules.Clean(reason,true);
        if(sourceId==Guid.Empty||clean.Length is <10 or >500)return new(422,"Ghi kết quả xử lý từ 10–500 ký tự.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
        var locked=await locks.AcquireMultipleAsync([ApplicationLockResource.AdminInvariant,ApplicationLockResource.ForReview(sourceId,source==ReviewSource.Spa)],cancellationToken:ct);
        if(!locked.IsAcquired)return new(locked.HttpStatusCode??503,"Vui lòng thử lại.");
        if(!await access.Role(admin,"ADMIN",ct))return new(403,"Không có quyền.");
        var root=await Root(source,sourceId,ct);if(root is null)return new(404,"Không tìm thấy.");
        var revisions=Revisions(source,root.Id);
        var row=await db.ReviewReports.SingleOrDefaultAsync(r=>r.Id==reportId&&revisions.Any(v=>v.Id==r.ReviewRevisionId),ct);
        if(row is null)return new(404,"Không tìm thấy báo cáo.");
        if(row.Status!="OPEN")return new(409,"Báo cáo đã được xử lý.");
        row.Status=dismissed?"DISMISSED":"REVIEWED";row.ResolvedByUserId=admin;row.ResolvedAtUtc=clock.GetUtcNow().UtcDateTime;row.Resolution=clean;
        Audit(admin,"ADMIN",root.Id,source,"REVIEW_REPORT_RESOLVED","Đã ghi nhận kết quả xem xét báo cáo.");
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(200,"Đã xử lý báo cáo. Trạng thái công khai chỉ thay đổi qua thao tác kiểm duyệt riêng.");
    }
    internal Task<ReviewReportItem[]> Reports(ReviewSource source,Guid rootId,CancellationToken ct)=>
        (from v in Revisions(source,rootId) join report in db.ReviewReports.AsNoTracking() on v.Id equals report.ReviewRevisionId
         orderby report.Status=="OPEN" descending,report.CreatedAtUtc descending
         select new ReviewReportItem(report.Id,v.RevisionNumber,report.Category,report.Reason,report.Status,report.Resolution,report.CreatedAtUtc)).Take(100).ToArrayAsync(ct);
    internal Task<ReviewTicketItem[]> Tickets(Guid actor,string role,ReviewSource source,Guid rootId,CancellationToken ct)
    {
        var links=db.ReviewSupportLinks.AsNoTracking().Where(l=>source==ReviewSource.Spa?l.GroomingReviewId==rootId:l.StayReviewId==rootId);
        if(role is not ("CUSTOMER" or "ADMIN"))return Task.FromResult(Array.Empty<ReviewTicketItem>());
        return SqlSupportService.Visible(db,actor,role).AsNoTracking().Where(t=>links.Any(l=>l.SupportRequestId==t.Id)||role=="CUSTOMER"&&(t.Status=="OPEN"||t.Status=="IN_PROGRESS"))
          .OrderByDescending(t=>links.Any(l=>l.SupportRequestId==t.Id)).ThenByDescending(t=>t.CreatedAtUtc)
          .Select(t=>new ReviewTicketItem(t.Id,t.TicketCode,t.Status,links.Any(l=>l.SupportRequestId==t.Id))).Take(40).ToArrayAsync(ct);
    }
    public async Task<ReviewLifecycleResult> Link(Guid user,ReviewSource source,Guid sourceId,Guid ticketId,CancellationToken ct)
    {
        if(ticketId==Guid.Empty||sourceId==Guid.Empty)return new(422,"Chọn yêu cầu hỗ trợ.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
        var locked=await locks.AcquireMultipleAsync([ApplicationLockResource.AdminInvariant,ApplicationLockResource.ForReview(sourceId,source==ReviewSource.Spa)],cancellationToken:ct);
        if(!locked.IsAcquired)return new(locked.HttpStatusCode??503,"Vui lòng thử lại.");
        var owner=await eligibility.ActiveCustomer(user,ct);var root=await Root(source,sourceId,ct);
        if(owner is null||root is null||root.CustomerId!=owner)return new(404,"Không tìm thấy đánh giá.");
        var ticket=await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(t=>t.Id==ticketId&&t.CustomerId==owner,ct);
        if(ticket is null||!SupportRules.IsG02(ticket))return new(404,"Không tìm thấy yêu cầu hỗ trợ.");
        if(await db.ReviewSupportLinks.AnyAsync(l=>l.SupportRequestId==ticketId&&(source==ReviewSource.Spa?l.GroomingReviewId==root.Id:l.StayReviewId==root.Id),ct))return new(200,"Yêu cầu đã được liên kết.");
        if(!SupportRules.Open(ticket.Status))return new(409,"Yêu cầu hỗ trợ đã kết thúc.");
        db.ReviewSupportLinks.Add(new(){SupportRequestId=ticketId,StayReviewId=source==ReviewSource.Stay?root.Id:null,GroomingReviewId=source==ReviewSource.Spa?root.Id:null,CreatedAtUtc=clock.GetUtcNow().UtcDateTime});
        Audit(user,"CUSTOMER",root.Id,source,"REVIEW_SUPPORT_LINKED","Khách chủ động liên kết đánh giá và yêu cầu hỗ trợ.");
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(200,"Đã liên kết đánh giá với yêu cầu hỗ trợ.");
    }
    internal static async Task<SupportReviewContext[]> Context(AppDbContext db,Guid ticketId,Guid customerId,CancellationToken ct)
    {
        var stay=from l in db.ReviewSupportLinks.AsNoTracking() join root in db.StayReviews.AsNoTracking() on l.StayReviewId equals (Guid?)root.Id
                 where l.SupportRequestId==ticketId&&root.CustomerId==customerId
                 select new{Kind="stay",SourceId=root.BookingId,root.Rating,Status=root.ModerationStatus,Withdrawn=root.WithdrawnAtUtc!=null};
        var spa=from l in db.ReviewSupportLinks.AsNoTracking() join root in db.GroomingReviews.AsNoTracking() on l.GroomingReviewId equals (Guid?)root.Id
                where l.SupportRequestId==ticketId&&root.CustomerId==customerId
                select new{Kind="spa",SourceId=root.AppointmentId,root.Rating,Status=root.ModerationStatus,Withdrawn=root.WithdrawnAtUtc!=null};
        return await stay.Concat(spa).OrderBy(x=>x.SourceId).Take(20).Select(x=>new SupportReviewContext(x.Kind,x.SourceId,x.Rating,x.Status,x.Withdrawn)).ToArrayAsync(ct);
    }
    private void Audit(Guid actor,string role,Guid id,ReviewSource source,string code,string summary)=>
        db.AuditLogs.Add(new(){ActorType="USER",ActorUserId=actor,ActorRoleSnapshot=role,ActionCode=code,EntityType=source==ReviewSource.Spa?"GroomingReview":"StayReview",EntityId=id.ToString("D"),Summary=summary,OccurredAtUtc=clock.GetUtcNow().UtcDateTime});
}
