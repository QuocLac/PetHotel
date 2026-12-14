using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Grooming;

public sealed class SqlGroomingCatalog(AppDbContext db, IApplicationLockManager locks, TimeProvider clock)
{
    public static IReadOnlyDictionary<string, string> Covers { get; } = new Dictionary<string, string>
    {
        ["/images/mypet/spa/bath.jpg"] = "Tắm và sấy dưỡng",
        ["/images/mypet/spa/deshed.jpg"] = "Chải lông và giảm rụng",
        ["/images/mypet/spa/cat-care.jpg"] = "Chải lông cho mèo",
        ["/images/mypet/spa/nails.jpg"] = "Cắt móng và chăm sóc bàn chân",
        ["/images/mypet/spa/trim.jpg"] = "Cắt tỉa tạo kiểu",
        ["/images/mypet/spa/ears.jpg"] = "Vệ sinh tai",
        ["/images/mypet/spa/cat-comfort.jpg"] = "Gói Cat Comfort",
        ["/images/mypet/spa/fresh-clean.jpg"] = "Gói Fresh & Clean",
        ["/images/mypet/spa/signature.jpg"] = "Gói MyPet Signature",
        ["/images/design-demo/grooming-care.jpg"] = "Tắm cho chó",
        ["/images/mypet/mypet-spa-01-hydro-wellness.jpg"] = "Không gian Spa (ảnh thư viện)",
        ["/images/mypet/mypet-spa-04-cat-conservatory.jpg"] = "Không gian chăm sóc mèo (ảnh thư viện)"
    };

    internal IQueryable<GroomingService> Offers() => db.Set<GroomingService>().AsNoTracking().AsSplitQuery()
        .Include(x => x.Category).Include(x => x.Rates)
        .Include(x => x.Components).ThenInclude(x => x.Service);

    // Keep tracking at the caller because this query also authorizes appointment writes.
    internal IQueryable<ApplicationUser> ActiveStaff() =>
        from staff in db.StaffProfiles
        join user in db.Users on staff.UserId equals user.Id
        where staff.IsActiveDuty && user.AccountStatus == "ACTIVE" &&
            (from member in db.UserRoles join role in db.Roles on member.RoleId equals role.Id
             where member.UserId == user.Id && role.NormalizedName == "STAFF" select member).Any()
        select user;

    internal Task<GroomingStaff[]> ActiveStaffOptions(CancellationToken ct) => ActiveStaff()
        .OrderBy(user => user.FullName).Select(user => new GroomingStaff(user.Id, user.FullName)).ToArrayAsync(ct);

    public async Task<GroomingService[]> PublicOffers(CancellationToken ct) =>
        (await Offers().Where(s => s.IsActive && s.Category.IsActive &&
                s.Rates.Any(r => r.IsActive) && !s.Components.Any(c => !c.Service.IsActive ||
                    !db.Set<GroomingCategory>().Any(k => k.Id == c.Service.CategoryId && k.IsActive)))
            .OrderBy(s => s.Category.Name).ThenBy(s => s.Name).ToArrayAsync(ct));

    public async Task<GroomingSettings> Settings(DateOnly date, CancellationToken ct)
    {
        var from = GroomingRules.Utc(date.ToDateTime(TimeOnly.MinValue));
        var to = from.AddDays(1);
        return new(
            await db.Set<GroomingCategory>().AsNoTracking().OrderBy(x => x.Name).ToArrayAsync(ct),
            await Offers().OrderBy(x => x.Name).ToArrayAsync(ct),
            await ActiveStaffOptions(ct),
            await db.Set<GroomingCapability>().AsNoTracking().ToArrayAsync(ct),
            await db.Set<GroomingShift>().AsNoTracking().Where(x => x.StartsAtUtc < to && x.EndsAtUtc > from)
                .OrderBy(s => s.StartsAtUtc).ToArrayAsync(ct),
            await db.AddonServices.AsNoTracking().Where(x => x.IsActive && x.PricingUnit != "PER_NIGHT")
                .OrderBy(x => x.Name).ToArrayAsync(ct), date);
    }

    public Task<GroomingResult> SaveCategory(Guid? id, string? name, bool active, CancellationToken ct) =>
        Write(async () =>
        {
            name = GroomingRules.Clean(name);
            if (name is null || name.Length > 100) return GroomingResult.Invalid("Nhập tên danh mục, tối đa 100 ký tự.");
            var rows = db.Set<GroomingCategory>();
            if (await rows.AnyAsync(x => x.Id != id && x.Name == name, ct))
                return GroomingResult.Conflict("Tên danh mục đã được sử dụng.");
            var category = id is Guid key ? await rows.FindAsync([key], ct) : new GroomingCategory();
            if (category is null) return GroomingResult.Missing();
            if (id is null) rows.Add(category);
            category.Name = name;
            category.IsActive = active;
            return GroomingResult.Saved();
        }, ct);

    public Task<GroomingResult> SaveService(Guid? id, Guid categoryId, string? name, string? description,
        string? cover, bool package, bool active, Guid? hotelAddonId, Guid[] componentIds, CancellationToken ct) =>
        Write(async () =>
        {
            name = GroomingRules.Clean(name);
            cover = GroomingRules.Clean(cover);
            description = GroomingRules.Clean(description);
            if (name is null || name.Length > 120 || description?.Length > 650 ||
                cover is not null && !Covers.ContainsKey(cover) || componentIds.Length > 8 ||
                componentIds.Distinct().Count() != componentIds.Length || package != (componentIds.Length > 0))
                return GroomingResult.Invalid("Kiểm tra tên, mô tả, ảnh và thành phần của gói.");
            if (!await db.Set<GroomingCategory>().AnyAsync(x => x.Id == categoryId, ct)) return GroomingResult.Missing();
            var rows = db.Set<GroomingService>();
            if (await rows.AnyAsync(x => x.Id != id && x.CategoryId == categoryId && x.Name == name, ct))
                return GroomingResult.Conflict("Tên dịch vụ đã được dùng trong danh mục này.");
            if (await rows.CountAsync(x => componentIds.Contains(x.Id) && !x.IsPackage && x.IsActive && x.Id != id, ct)
                != componentIds.Length)
                return GroomingResult.Invalid("Gói chỉ gồm các dịch vụ lẻ đang hoạt động.");
            if (hotelAddonId is Guid addonId && (!await db.AddonServices.AnyAsync(
                    x => x.Id == addonId && x.IsActive && x.PricingUnit != "PER_NIGHT", ct)
                || await rows.AnyAsync(x => x.Id != id && x.HotelAddonServiceId == addonId, ct)))
                return GroomingResult.Conflict("Dịch vụ thêm của Hotel chưa hợp lệ hoặc đã được liên kết.");

            var service = id is Guid key ? await rows.Include(x => x.Components).SingleOrDefaultAsync(x => x.Id == key, ct)
                : new GroomingService { Id = Guid.NewGuid(), IsPackage = package };
            if (service is null) return GroomingResult.Missing();
            if (service.IsPackage != package)
                return GroomingResult.Invalid("Để đổi loại, ngừng dịch vụ hiện tại và tạo dịch vụ hoặc gói mới.");
            if (id is null) rows.Add(service);
            service.CategoryId = categoryId;
            service.Name = name;
            service.Description = description;
            service.CoverPath = cover;
            service.IsActive = active;
            service.HotelAddonServiceId = hotelAddonId;
            foreach (var component in service.Components.Where(x => !componentIds.Contains(x.ServiceId)).ToArray())
                db.Remove(component);
            foreach (var component in componentIds.Where(x => service.Components.All(c => c.ServiceId != x)))
                service.Components.Add(new() { PackageId = service.Id, ServiceId = component });
            return GroomingResult.Saved(service.Id);
        }, ct);

    public Task<GroomingResult> SaveRate(Guid serviceId, Guid? replace, string species, string coat,
        decimal from, decimal? under, decimal price, int minutes, int buffer, CancellationToken ct) =>
        Write(async () =>
        {
            if (species is not ("DOG" or "CAT") || coat is not ("SHORT" or "LONG") ||
                from != 0 && !GroomingRules.Weight(from) || under is decimal upper && (!GroomingRules.Weight(upper) || upper <= from) ||
                !GroomingRules.Dong(price) || minutes is < 5 or > 360 || buffer is < 0 or > 120)
                return GroomingResult.Invalid("Kiểm tra loài, loại lông, khoảng cân, giá, thời lượng và thời gian đệm.");
            if (!await db.Set<GroomingService>().AnyAsync(x => x.Id == serviceId, ct)) return GroomingResult.Missing();
            var rates = db.Set<GroomingRate>();
            if (await rates.AnyAsync(x => x.ServiceId == serviceId && x.IsActive && x.Id != replace &&
                x.Species == species && x.Coat == coat && (under == null || x.FromKg < under) &&
                (x.UnderKg == null || from < x.UnderKg), ct))
                return GroomingResult.Conflict("Khoảng cân này trùng một mức giá đang áp dụng.");
            if (replace is Guid key)
            {
                var old = await rates.SingleOrDefaultAsync(x => x.Id == key && x.ServiceId == serviceId && x.IsActive, ct);
                if (old is null) return GroomingResult.Missing();
                old.IsActive = false;
            }
            rates.Add(new()
            {
                ServiceId = serviceId, Species = species, Coat = coat, FromKg = from, UnderKg = under,
                Price = price, Minutes = minutes, BufferMinutes = buffer
            });
            return GroomingResult.Saved(serviceId);
        }, ct);

    public Task<GroomingResult> RetireRate(Guid id, CancellationToken ct) => Write(async () =>
    {
        var rate = await db.Set<GroomingRate>().FindAsync([id], ct);
        if (rate is null) return GroomingResult.Missing();
        rate.IsActive = false;
        return GroomingResult.Saved(rate.ServiceId);
    }, ct);

    public Task<GroomingResult> SaveCapability(Guid staffId, Guid serviceId, bool enabled, CancellationToken ct) =>
        Write(async () =>
        {
            if (!await ActiveStaff().AnyAsync(user => user.Id == staffId, ct) ||
                !await db.Set<GroomingService>().AnyAsync(x => x.Id == serviceId, ct))
                return GroomingResult.Missing();
            var rows = db.Set<GroomingCapability>();
            var row = await rows.FindAsync([staffId, serviceId], ct);
            if (row is null && enabled) rows.Add(new() { StaffUserId = staffId, ServiceId = serviceId });
            if (row is not null && !enabled)
            {
                var now = clock.GetUtcNow().UtcDateTime;
                if (await db.Set<GroomingAppointment>().AnyAsync(a => a.StaffUserId == staffId &&
                    ((a.Status == GroomingStatus.Confirmed && a.ReservedUntilUtc > now) || a.Status == GroomingStatus.CheckedIn ||
                        a.Status == GroomingStatus.InProgress) &&
                    a.Lines.Any(l => l.ServiceId == serviceId && l.Status == GroomingLineStatus.Agreed), ct))
                    return GroomingResult.Conflict("Cần điều phối lại các lịch đã giao trước khi gỡ năng lực.");
                rows.Remove(row);
            }
            return GroomingResult.Saved();
        }, ct);

    public Task<GroomingResult> SaveShift(Guid staffId, DateOnly date, TimeOnly start, TimeOnly end,
        bool unavailable, string? note, CancellationToken ct) => Write(async () =>
    {
        var today = DateOnly.FromDateTime(GroomingRules.InVietnam(clock.GetUtcNow().UtcDateTime));
        if (date < today || date.DayNumber - today.DayNumber > GroomingRules.ScheduleHorizonDays ||
            start >= end || note?.Length > 200)
            return GroomingResult.Invalid("Giờ kết thúc phải sau giờ bắt đầu, trong ngày và trong 90 ngày tới.");
        if (!await ActiveStaff().AnyAsync(user => user.Id == staffId, ct)) return GroomingResult.Missing();
        var from = GroomingRules.Utc(date.ToDateTime(start));
        var to = GroomingRules.Utc(date.ToDateTime(end));
        if (unavailable && await ActiveOverlapping(staffId, from, to).AnyAsync(ct))
            return GroomingResult.Conflict("Khoảng nghỉ trùng lịch đã xác nhận. Điều phối lại lịch trước.");
        if (await db.Set<GroomingShift>().AnyAsync(x => x.StaffUserId == staffId && x.IsUnavailable == unavailable &&
            x.StartsAtUtc < to && from < x.EndsAtUtc, ct))
            return GroomingResult.Conflict("Đã có khoảng làm việc hoặc nghỉ cùng loại bị trùng giờ.");
        db.Add(new GroomingShift { StaffUserId = staffId, StartsAtUtc = from, EndsAtUtc = to,
            IsUnavailable = unavailable, Note = GroomingRules.Clean(note) });
        return GroomingResult.Saved();
    }, ct);

    public Task<GroomingResult> RemoveShift(Guid id, CancellationToken ct) => Write(async () =>
    {
        var shift = await db.Set<GroomingShift>().FindAsync([id], ct);
        if (shift is null) return GroomingResult.Missing();
        if (shift.EndsAtUtc <= clock.GetUtcNow().UtcDateTime)
            return GroomingResult.Conflict("Giờ làm đã qua được giữ để đối chiếu công suất.");
        if (!shift.IsUnavailable && await ActiveOverlapping(shift.StaffUserId, shift.StartsAtUtc, shift.EndsAtUtc).AnyAsync(ct))
            return GroomingResult.Conflict("Cần điều phối lại các lịch đã giao trước khi bỏ ca.");
        db.Remove(shift);
        return GroomingResult.Saved();
    }, ct);

    private IQueryable<GroomingAppointment> ActiveOverlapping(Guid staffId, DateTime from, DateTime to)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return db.Set<GroomingAppointment>().Where(x => x.StaffUserId == staffId && x.StartsAtUtc < to &&
            (x.Status == GroomingStatus.Confirmed && from < x.ReservedUntilUtc ||
             (x.Status == GroomingStatus.CheckedIn || x.Status == GroomingStatus.InProgress) &&
                (from < x.ReservedUntilUtc || x.ReservedUntilUtc <= now)));
    }

    internal async Task<GroomingResult> Write(Func<Task<GroomingResult>> work, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
            var acquired = await locks.AcquireMultipleAsync(
                [ApplicationLockResource.Inventory, ApplicationLockResource.AdminInvariant], cancellationToken: ct);
            if (!acquired.IsAcquired)
                return GroomingResult.Conflict("Một cập nhật đang được xử lý. Vui lòng thử lại.");
            var result = await work();
            if (result.Succeeded)
            {
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            return result;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return GroomingResult.Conflict("Dữ liệu vừa thay đổi. Tải lại để kiểm tra trước khi thử lại.");
        }
        catch (SqlException ex) when (ex.Number is 1205 or 1222)
        {
            return GroomingResult.Conflict("Lịch hoặc giao dịch đang được cập nhật. Vui lòng thử lại.");
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
}
