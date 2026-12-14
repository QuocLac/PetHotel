using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Reviews;

namespace PetHotel.Infrastructure.Persistence.Grooming;

public sealed partial class SqlGroomingAppointments
{
    public Task<GroomingResult> Operate(GroomingActor actor, Guid id, GroomingCommand input, CancellationToken ct) =>
        Write(actor, id, row => Operate(actor, row, input, ct), ct);

    private async Task<GroomingResult> Operate(GroomingActor actor, GroomingAppointment row, GroomingCommand input,
        CancellationToken ct)
    {
        var note = GroomingRules.Clean(input.Note);
        if (note?.Length > 600) return GroomingResult.Invalid("Ghi chú tối đa 600 ký tự.");
        var admin = actor.Role == "ADMIN";
        var customer = actor.Role == "CUSTOMER";
        var operations = admin || actor.Role == "STAFF";
        var linked = row.BookingAddonItemId is not null;
        var kind = GroomingEventKind.Progress;
        var notify = true;
        var visible = true;
        switch (input.Action)
        {
            case GroomingAction.Assign when admin && row.Status is GroomingStatus.Pending or GroomingStatus.Confirmed:
            {
                if (input.StaffId is not Guid staff || input.LocalStart is not DateTime time || time.Year is < 2000 or > 2100)
                    return GroomingResult.Invalid("Chọn groomer và giờ bắt đầu.");
                var isConfirmed = row.Status == GroomingStatus.Confirmed;
                var end = GroomingRules.Utc(time).AddMinutes(GroomingScheduling.ReservedMinutes(Agreed(row)));
                if (linked && !await HotelWindow(row, GroomingRules.Utc(time), end, false, ct))
                    return GroomingResult.Conflict("Lịch phải nằm trong kỳ lưu trú và dòng dịch vụ còn hiệu lực.");
                var slots = await Slots(DateOnly.FromDateTime(time), row.PetId, Agreed(row), row.Id, ct);
                if (!slots.Any(s => s.LocalStart == time && s.Staff.Any(g => g.UserId == staff)))
                    return GroomingResult.Conflict("Groomer hoặc thú cưng không rảnh trong toàn bộ thời lượng và thời gian đệm.");
                row.StartsAtUtc = GroomingRules.Utc(time);
                row.ReservedUntilUtc = end;
                row.StaffUserId = staff;
                row.RequestedStartUtc = null;
                row.ConfirmedAtUtc ??= Now;
                row.Status = GroomingStatus.Confirmed;
                if (row.BookingAddonItemId is Guid addon)
                    (await db.BookingAddonItems.SingleAsync(a => a.Id == addon, ct)).ScheduledForDate = DateOnly.FromDateTime(time);
                kind = isConfirmed ? GroomingEventKind.Rescheduled : GroomingEventKind.Confirmed;
                note = isConfirmed ? "MyPet đã cập nhật giờ hẹn hoặc groomer." : "MyPet đã xác nhận lịch hẹn.";
                break;
            }
            case GroomingAction.RequestMove when customer && !linked && row.Status is GroomingStatus.Pending or GroomingStatus.Confirmed:
            {
                if (input.LocalStart is not DateTime time || time.Year is < 2000 or > 2100)
                    return GroomingResult.Invalid("Chọn giờ hẹn đề nghị.");
                var slots = await Slots(DateOnly.FromDateTime(time), row.PetId, Agreed(row), row.Id, ct);
                if (!slots.Any(s => s.LocalStart == time))
                    return GroomingResult.Conflict("Giờ đề nghị chưa có groomer phù hợp.");
                row.RequestedStartUtc = GroomingRules.Utc(time);
                kind = GroomingEventKind.RescheduleRequested;
                notify = false;
                note ??= "Chủ nuôi đề nghị đổi giờ. Giờ đã xác nhận vẫn được giữ đến khi MyPet duyệt.";
                break;
            }
            case GroomingAction.DeclineMove when admin && row.RequestedStartUtc is not null:
                if (note is null) return GroomingResult.Invalid("Nhập lý do giữ nguyên giờ hẹn.");
                row.RequestedStartUtc = null;
                kind = GroomingEventKind.RescheduleDeclined;
                break;
            case GroomingAction.Cancel when (customer && !linked || admin) && GroomingRules.CanMove(row.Status, GroomingStatus.Cancelled):
            case GroomingAction.Reject when admin && GroomingRules.CanMove(row.Status, GroomingStatus.Rejected):
            case GroomingAction.NoShow when admin && !linked && row.StartsAtUtc <= Now &&
                GroomingRules.CanMove(row.Status, GroomingStatus.NoShow):
            {
                if (note is null) return GroomingResult.Invalid("Nhập lý do để lưu lịch sử.");
                if (linked)
                {
                    var result = await SettleHotel(actor, row, false, note, ct);
                    if (!result.Succeeded) return result;
                }
                var closedStatus = input.Action switch
                {
                    GroomingAction.Reject => GroomingStatus.Rejected,
                    GroomingAction.NoShow => GroomingStatus.NoShow,
                    _ => GroomingStatus.Cancelled
                };
                row.CloseWithoutCare(closedStatus, Now);
                kind = closedStatus switch
                {
                    GroomingStatus.Rejected => GroomingEventKind.Rejected,
                    GroomingStatus.NoShow => GroomingEventKind.NoShow,
                    _ => GroomingEventKind.Cancelled
                };
                notify = !customer;
                break;
            }
            case GroomingAction.CheckIn when operations && row.Status == GroomingStatus.Confirmed:
            {
                if (note is null || input.Weight is not decimal weight || !GroomingRules.Weight(weight))
                    return GroomingResult.Invalid("Xác nhận cân nặng và ghi nhận tình trạng lông, da, hành vi và dấu hiệu bất thường.");
                if (DateOnly.FromDateTime(GroomingRules.InVietnam(row.StartsAtUtc)) != Today)
                    return GroomingResult.Conflict("Chỉ tiếp nhận trong ngày đã xác nhận.");
                if (linked && !await HotelWindow(row, row.StartsAtUtc, row.ReservedUntilUtc, true, ct))
                    return GroomingResult.Conflict("Thú cưng cần được tiếp nhận vào kỳ lưu trú trước.");
                if (await Rows.AnyAsync(a => a.Id != row.Id && a.PetId == row.PetId &&
                    a.CheckedInAtUtc != null && a.HandedOverAtUtc == null, ct))
                    return GroomingResult.Conflict("Bé còn trong một lượt chăm sóc chưa bàn giao.");
                row.CheckedInAtUtc = Now;
                row.IntakeWeightKg = weight;
                row.IntakeNote = note;
                row.RequestedStartUtc = null;
                if (!input.Safe)
                {
                    row.EndCare(Now, completedServices: 0, stopReason: note);
                    kind = GroomingEventKind.Interrupted;
                    note = "MyPet dừng lịch sau khi kiểm tra tiếp nhận. Vui lòng liên hệ để đón bé.";
                    break;
                }
                row.Status = GroomingStatus.CheckedIn;
                kind = GroomingEventKind.CheckedIn;
                note = "MyPet đã tiếp nhận và kiểm tra tình trạng của bé.";
                break;
            }
            case GroomingAction.ReassignAfterIntake when admin && row.Status == GroomingStatus.CheckedIn:
            {
                if (input.StaffId is not Guid replacement || note is null)
                    return GroomingResult.Invalid("Chọn groomer thay thế và ghi lý do.");
                if (!await CanPerform(replacement, row, ct))
                    return GroomingResult.Conflict("Groomer thay thế chưa hoạt động hoặc chưa đủ năng lực.");
                var start = Now;
                var end = start.AddMinutes(GroomingScheduling.ReservedMinutes(Agreed(row)));
                if (end <= start || linked && !await HotelWindow(row, start, end, true, ct) ||
                    !await WorkWindowAvailable(row, replacement, start, end, start, ct))
                    return GroomingResult.Conflict("Groomer thay thế không có khung giờ phù hợp cho toàn bộ dịch vụ.");
                row.StaffUserId = replacement;
                if (end > row.ReservedUntilUtc) row.ReservedUntilUtc = end;
                await Record(row, actor.UserId, GroomingEventKind.Rescheduled, note, ct, visible: false);
                kind = GroomingEventKind.Rescheduled;
                note = "MyPet đã thay groomer phụ trách. Bé vẫn đang được MyPet chăm sóc.";
                break;
            }
            case GroomingAction.Start when operations && row.Status == GroomingStatus.CheckedIn:
                if (row.StaffUserId is not Guid groomer || !await CanPerform(groomer, row, ct))
                    return GroomingResult.Conflict("Lịch cần groomer đang hoạt động và đủ năng lực cho dịch vụ. Hãy điều phối lại.");
                if (row.Lines.Any(l => l.Status == GroomingLineStatus.Proposed) || Agreed(row).Length == 0)
                    return GroomingResult.Conflict("Cần xử lý báo giá đang chờ và xác nhận ít nhất một dịch vụ.");
                var actualStart = Now;
                var plannedEnd = actualStart.AddMinutes(GroomingScheduling.ReservedMinutes(Agreed(row)));
                if (linked && !await HotelWindow(row, actualStart, plannedEnd, true, ct))
                    return GroomingResult.Conflict("Ca Grooming thực tế phải nằm trong kỳ lưu trú hiện tại.");
                if (!await WorkWindowAvailable(row, groomer, actualStart, plannedEnd, actualStart, ct))
                    return GroomingResult.Conflict("Thời lượng thực tế trùng lịch khác hoặc vượt ca làm. Hãy điều phối trước khi bắt đầu.");
                if (plannedEnd > row.ReservedUntilUtc) row.ReservedUntilUtc = plannedEnd;
                row.Status = GroomingStatus.InProgress;
                row.StartedAtUtc = actualStart;
                row.PerformedByUserId = groomer;
                kind = GroomingEventKind.Started;
                note = "Groomer đã bắt đầu chăm sóc.";
                break;
            case GroomingAction.Progress when operations && row.Status == GroomingStatus.InProgress:
                if (note is null) return GroomingResult.Invalid("Nhập nội dung cập nhật.");
                notify = false;
                break;
            case GroomingAction.Done when operations && row.Status == GroomingStatus.InProgress:
            case GroomingAction.Omit when operations && row.Status is GroomingStatus.CheckedIn or GroomingStatus.InProgress:
            {
                var current = row.Lines.SingleOrDefault(l => l.Id == input.ItemId && l.Status == GroomingLineStatus.Agreed);
                if (current is null) return GroomingResult.Missing();
                if (row.Lines.Any(l => l.Status == GroomingLineStatus.Proposed && l.ReplacesLineId == current.Id))
                    return GroomingResult.Conflict("Cần xử lý báo giá thay thế trước.");
                if (input.Action == GroomingAction.Done && current.IsPackage && !input.Safe)
                    return GroomingResult.Invalid("Chỉ hoàn tất gói sau khi thực hiện đủ các thành phần.");
                if (input.Action == GroomingAction.Omit && note is null)
                    return GroomingResult.Invalid("Nhập lý do dịch vụ không thực hiện.");
                current.Status = input.Action == GroomingAction.Done ? GroomingLineStatus.Completed : GroomingLineStatus.Omitted;
                note = input.Action == GroomingAction.Done ? $"Đã hoàn thành {current.Name}." : $"Bỏ qua {current.Name}. {note}";
                notify = false;
                break;
            }
            case GroomingAction.Propose when operations && !linked && row.Status is GroomingStatus.CheckedIn or GroomingStatus.InProgress:
            {
                var result = await Propose(row, input, ct);
                if (!result.Succeeded) return result;
                kind = GroomingEventKind.ChangeProposed;
                note = "MyPet gửi đề xuất điều chỉnh dịch vụ. Xem giá và phản hồi trong chi tiết lịch.";
                break;
            }
            case GroomingAction.Approve when customer && row.Status is GroomingStatus.CheckedIn or GroomingStatus.InProgress:
            case GroomingAction.Decline when customer && row.Status is GroomingStatus.CheckedIn or GroomingStatus.InProgress:
            {
                var line = row.Lines.SingleOrDefault(l => l.Id == input.ItemId && l.Status == GroomingLineStatus.Proposed);
                if (line is null) return GroomingResult.Missing();
                if (input.Action == GroomingAction.Decline)
                {
                    line.Status = GroomingLineStatus.Declined;
                    kind = GroomingEventKind.ChangeDeclined;
                    note = "Chủ nuôi không đồng ý thay đổi. Báo giá trước đó vẫn có hiệu lực.";
                }
                else
                {
                    var previous = row.Lines.SingleOrDefault(l => l.Id == line.ReplacesLineId && l.Status == GroomingLineStatus.Agreed);
                    if (line.ReplacesLineId is not null && previous is null)
                        return GroomingResult.Conflict("Dịch vụ gốc đã thay đổi. MyPet cần gửi lại đề xuất.");
                    var services = Agreed(row).Where(l => l.Id != previous?.Id).Append(line).ToArray();
                    var end = (row.StartedAtUtc ?? row.StartsAtUtc).AddMinutes(GroomingScheduling.ReservedMinutes(services));
                    if (end > row.ReservedUntilUtc && !await CanExtend(row, end, ct))
                        return GroomingResult.Conflict("Thời gian bổ sung trùng lịch khác. Hãy để MyPet điều phối.");
                    if (previous is not null) previous.Status = GroomingLineStatus.Omitted;
                    if (end > row.ReservedUntilUtc) row.ReservedUntilUtc = end;
                    line.Status = GroomingLineStatus.Agreed;
                    line.AcceptedByUserId = actor.UserId;
                    line.AcceptedAtUtc = Now;
                    kind = GroomingEventKind.ChangeAccepted;
                    note = "Chủ nuôi đã chấp thuận mức giá trên dòng điều chỉnh.";
                }
                notify = false;
                break;
            }
            case GroomingAction.Ready when operations && row.Status == GroomingStatus.InProgress:
            {
                if (row.Lines.Any(l => l.Status is GroomingLineStatus.Agreed or GroomingLineStatus.Proposed))
                    return GroomingResult.Conflict("Chốt kết quả từng dịch vụ và xử lý các đề xuất trước khi báo đón.");
                var performed = GroomingBalance.CompletedServices(row.Lines);
                if (linked)
                {
                    var completed = row.Lines.Any(l => l.Status == GroomingLineStatus.Completed);
                    var result = await SettleHotel(actor, row, completed, "Đã chốt kết quả lịch Grooming.", ct);
                    if (!result.Succeeded) return result;
                }
                row.EndCare(Now, performed);
                kind = GroomingEventKind.Ready;
                note = linked ? "Bé đã hoàn thành ca Grooming. Khoản phí được cập nhật trong kỳ lưu trú."
                    : "Bé đã sẵn sàng để đón. Xem các dịch vụ đã thực hiện và số tiền cần thanh toán.";
                break;
            }
            case GroomingAction.Interrupt when operations && GroomingRules.CanMove(row.Status, GroomingStatus.Interrupted):
                if (note is null) return GroomingResult.Invalid("Ghi rõ tình trạng, hành động đã xử lý và lý do dừng dịch vụ.");
                foreach (var line in row.Lines.Where(l => l.Status is GroomingLineStatus.Agreed or GroomingLineStatus.Proposed))
                    line.Status = GroomingLineStatus.Omitted;
                row.EndCare(Now, GroomingBalance.CompletedServices(row.Lines), stopReason: note);
                await Record(row, actor.UserId, GroomingEventKind.Interrupted, note, ct, visible: false);
                kind = GroomingEventKind.Interrupted;
                note = "MyPet đã dừng chăm sóc vì có tình trạng cần xử lý. Hãy liên hệ MyPet để nhận thông tin và đón bé.";
                break;
            case GroomingAction.HandOver when operations && row.HandedOverAtUtc is null &&
                row.Status is GroomingStatus.ReadyForPickup or GroomingStatus.Interrupted:
                if (note is null || !input.Safe) return GroomingResult.Invalid("Xác nhận đúng người đón và ghi chú bàn giao.");
                if (!linked && row.Status == GroomingStatus.ReadyForPickup)
                {
                    var (balance, hold, _) = await SettlementBalance(row, ct);
                    if (hold || balance.Pending > 0 || balance.Received != balance.Total)
                        return GroomingResult.Conflict("Cần hoàn tất đối soát thanh toán trước khi bàn giao bé.");
                }
                row.HandOver(Now);
                if (!linked) await SqlReviewInvitations.SpaCompleted(db, row, Now, ct);
                await Record(row, actor.UserId, GroomingEventKind.HandedOver, note, ct, visible: false);
                kind = GroomingEventKind.HandedOver;
                note = linked ? "Groomer đã bàn giao bé lại đội ngũ lưu trú." : "MyPet đã bàn giao bé.";
                break;
            case GroomingAction.ReconcileHotel when admin && linked && row.Status == GroomingStatus.Interrupted:
            {
                var performed = row.Lines.Any(l => l.Status == GroomingLineStatus.Completed);
                var result = await SettleHotel(actor, row, performed, "Đối chiếu sau khi dừng lịch Grooming.", ct);
                if (!result.Succeeded) return result;
                note = "MyPet đã đối chiếu dịch vụ Grooming trong kỳ lưu trú.";
                break;
            }
            default:
                return GroomingResult.Invalid("Thao tác này chưa phù hợp với vai trò hoặc trạng thái lịch.");
        }

        await Record(row, actor.UserId, kind, note, ct, visible, notify);
        return GroomingResult.Saved(row.Id);
    }

    private async Task<GroomingResult> Propose(GroomingAppointment row, GroomingCommand input, CancellationToken ct)
    {
        if (row.Lines.Any(l => l.Status == GroomingLineStatus.Proposed) || row.Lines.Count >= 30 ||
            row.StaffUserId is not Guid user || input.ItemId is not Guid serviceId)
            return GroomingResult.Conflict("Cần chốt đề xuất hiện tại và chọn dịch vụ còn phù hợp.");
        var prior = row.Lines.SingleOrDefault(l => l.Id == input.ReplacesLineId && l.Status == GroomingLineStatus.Agreed);
        if (input.ReplacesLineId is not null && prior is null)
            return GroomingResult.Invalid("Chỉ thay mức giá của dịch vụ chưa thực hiện.");
        if (prior is not null && prior.ServiceId != serviceId)
            return GroomingResult.Invalid("Dòng thay giá phải cùng dịch vụ. Đề xuất riêng nếu thêm dịch vụ mới.");
        var current = Agreed(row).Where(l => l.Id != prior?.Id).ToArray();
        if (current.Any(l => l.ServiceId == serviceId) || current.Length >= 6)
            return GroomingResult.Invalid("Dịch vụ đã có trong lịch hoặc lịch đã đủ số dòng.");
        if (!await db.Set<GroomingCapability>().AnyAsync(s => s.StaffUserId == user && s.ServiceId == serviceId, ct))
            return GroomingResult.Conflict("Groomer chưa có năng lực thực hiện dịch vụ này.");
        var offer = (await catalog.PublicOffers(ct)).SingleOrDefault(x => x.Id == serviceId);
        var rate = offer?.Rates.SingleOrDefault(x => GroomingRules.Fits(x, row.Species, row.Coat, row.IntakeWeightKg ?? row.QuotedWeightKg));
        if (offer is null || rate is null) return GroomingResult.Invalid("Chưa có bảng giá áp dụng cho tình trạng đã tiếp nhận.");
        var currentServices = await catalog.Offers().Where(x => current.Select(l => l.ServiceId).Contains(x.Id)).ToArrayAsync(ct);
        if (currentServices.Any(s => s.IsPackage && offer.IsPackage || s.Components.Any(c => c.ServiceId == offer.Id) ||
                offer.Components.Any(c => c.ServiceId == s.Id)))
            return GroomingResult.Conflict("Dịch vụ trùng phần đã có trong một gói của lịch.");
        var candidate = GroomingRules.Snapshot(offer, rate);
        var serviceStart = GroomingRules.InVietnam(row.StartedAtUtc ?? row.StartsAtUtc);
        var reserved = GroomingScheduling.ReservedMinutes(current.Append(candidate));
        if (!await PriceLines([candidate], DateOnly.FromDateTime(serviceStart), TimeOnly.FromDateTime(serviceStart),
            row.Species, row.IntakeWeightKg ?? row.QuotedWeightKg, reserved, ct))
            return GroomingResult.Invalid("MyPet cần kiểm tra giá áp dụng trước khi đề xuất thay đổi.");
        var end = (row.StartedAtUtc ?? row.StartsAtUtc).AddMinutes(reserved);
        if (end > row.ReservedUntilUtc && !await CanExtend(row, end, ct))
            return GroomingResult.Conflict("Thời gian bổ sung trùng lịch hoặc vượt ca làm việc.");
        candidate.Status = GroomingLineStatus.Proposed;
        candidate.ReplacesLineId = prior?.Id;
        candidate.AppointmentId = row.Id;
        db.Add(candidate);
        return GroomingResult.Saved();
    }

    private async Task<bool> CanPerform(Guid staff, GroomingAppointment row, CancellationToken ct)
    {
        if (!await catalog.ActiveStaff().AnyAsync(user => user.Id == staff, ct)) return false;
        var required = Agreed(row).Select(l => l.ServiceId).Distinct().ToArray();
        return required.Length > 0 && await db.Set<GroomingCapability>().CountAsync(c =>
            c.StaffUserId == staff && required.Contains(c.ServiceId), ct) == required.Length;
    }

    private async Task<bool> CanExtend(GroomingAppointment row, DateTime end, CancellationToken ct)
    {
        var now = Now;
        if (row.StaffUserId is not Guid staff || end > (row.StartedAtUtc ?? row.StartsAtUtc).AddHours(8) || end <= now)
            return false;
        if (row.BookingAddonItemId is not null && !await HotelWindow(row, row.StartsAtUtc, end, false, ct))
            return false;
        return await WorkWindowAvailable(row, staff, row.StartedAtUtc ?? row.StartsAtUtc, end, now, ct);
    }

    private async Task<bool> WorkWindowAvailable(GroomingAppointment row, Guid staffId, DateTime start,
        DateTime end, DateTime now, CancellationToken ct)
    {
        var shifts = await db.Set<GroomingShift>().AsNoTracking().Where(s => s.StaffUserId == staffId &&
            s.StartsAtUtc < end && s.EndsAtUtc > start).ToArrayAsync(ct);
        var busy = await Reservations(start, end, row.PetId, [staffId], row.Id, now, ct);
        return !busy.Any(a => a.ConflictsWithPet(row.PetId, start, end)) &&
            GroomingScheduling.StaffAvailable(staffId, start, end, now, shifts, busy);
    }
}
