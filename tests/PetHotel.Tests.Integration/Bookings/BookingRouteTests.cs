using System.Net;
using System.Reflection;
using System.Data;
using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Areas.Customer.Models.Bookings;
using PetHotel.Web.Controllers;
using PetHotel.Web.Models.Bookings;
using CustomerBookings = PetHotel.Web.Areas.Customer.Controllers.BookingsController;
using AdminBookings = PetHotel.Web.Areas.Admin.Controllers.BookingsController;
using StaffBookings = PetHotel.Web.Areas.Staff.Controllers.BookingsController;

namespace PetHotel.Tests.Integration.Bookings;

public sealed class BookingRouteTests
{
    [Fact]
    public async Task PetPickerShowsTheConflictingStayBeforeASelection()
    {
        var fixture = new PetPickerFixture();
        await using var host = new AuthHost(services =>
            services.Configure<MvcOptions>(options => options.Filters.Add(fixture)));
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Customer/Bookings/New");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        var blocked = Card(fixture.BlockedId);
        Assert.Contains("data-stay-conflict=\"true\"", blocked);
        Assert.Contains("disabled=\"disabled\"", blocked);
        Assert.DoesNotContain("checked=\"checked\"", blocked);
        Assert.Contains("Trùng yêu cầu chờ xác nhận", blocked);
        Assert.Contains($"href=\"/Customer/Bookings/{fixture.PendingId}\"", blocked);
        Assert.Contains("10:00 05/01/2027 – 12:00 05/01/2027", blocked);
        var current = Card(fixture.CurrentlyStayingId);
        Assert.Contains("Đang lưu trú", current);
        Assert.DoesNotContain("disabled=\"disabled\"", current);
        Assert.Contains("Xem tổng tiền", html);

        string Card(Guid id)
        {
            var start = html.IndexOf($"id=\"booking-pet-{id:N}\"", StringComparison.Ordinal);
            Assert.True(start > 0);
            return html[html.LastIndexOf("<article", start, StringComparison.Ordinal)..html.IndexOf("</article>", start, StringComparison.Ordinal)];
        }
    }

    [Theory]
    [InlineData("Customer", "CUSTOMER")]
    [InlineData("Staff", "STAFF")]
    [InlineData("Admin", "ADMIN")]
    public async Task BookingListsRenderRetryableErrorWhenSqlCancelsWhileRequestIsStillOpen(string area, string role)
    {
        await using var host = new AuthHost(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IAdminService>(new AdminReadStub()));
            services.Replace(ServiceDescriptor.Scoped(_ => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer("Server=127.0.0.1,1;Database=PetHotelFixture;Integrated Security=True")
                .AddInterceptors(new CancelledSql()).Options)));
        });
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, $"/{area}/Bookings");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("MyPet chưa tải được danh sách lưu trú. Vui lòng tải lại trang.",
            WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }

    private sealed class CancelledSql : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => throw new OperationCanceledException("SQL operation canceled independently of the HTTP request.");
    }

    [Fact]
    public async Task AdminListLoadsAPageThenReadsRelatedRecordsOnlyForThatPage()
    {
        var sql = new BookingPageSql();
        await using var host = new AuthHost(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IAdminService>(new AdminReadStub()));
            services.Replace(ServiceDescriptor.Scoped(_ => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer("Server=127.0.0.1,1;Database=PetHotelFixture;Integrated Security=True")
                .AddInterceptors(new SuppressSqlOpen(), sql).Options)));
        });
        host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Admin/Bookings");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.True(response.StatusCode == HttpStatusCode.OK, html[..Math.Min(html.Length, 1000)]);
        Assert.Contains("Bắp Nhỏ", html);
        Assert.Contains("12:00 05/01/2027", html);
        Assert.Contains("/RoomPhotos/" + sql.PhotoId, html);
        Assert.Equal(4, sql.Commands.Count);
        Assert.Contains("FETCH NEXT", sql.Commands[1], StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RoomTypeMedia", sql.Commands[1]);
        Assert.Contains("BookingPetItem", sql.Commands[2]);
        Assert.Contains("RoomTypeMedia", sql.Commands[3]);
    }

    private sealed class SuppressSqlOpen : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(InterceptionResult.Suppress());
    }

    [Fact]
    public async Task PetPickerQueriesTheTimeOverlapAndOwnerInSql()
    {
        var sql = new EmptyStaySql();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=PetHotelFixture;Integrated Security=True")
            .AddInterceptors(new SuppressSqlOpen(), sql).Options);
        var availability = new SqlStayAvailabilityService(db, TimeProvider.System);
        var date = new DateTime(2027, 1, 5, 10, 0, 0);
        var result = await availability.PetStayNotices(Guid.NewGuid(), [Guid.NewGuid()],
            new TimedStay(date, date.AddHours(2)), default);
        Assert.Empty(result);
        Assert.Equal(2, sql.Commands.Count);
        Assert.All(sql.Commands, command => Assert.Contains("CustomerProfile", command));
        Assert.Contains("TimedDepartureLocal", sql.Commands[0]);
        Assert.Contains("PlannedDropOffTime", sql.Commands[0]);
        Assert.Contains("CHECKED_IN", sql.Commands[1]);
    }

    private sealed class EmptyStaySql : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            using var table = new DataTable();
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.Copy().CreateDataReader()));
        }
    }

    private sealed class BookingPageSql : DbCommandInterceptor
    {
        private readonly Guid bookingId = Guid.NewGuid();
        private readonly Guid customerId = Guid.NewGuid();
        private readonly DateOnly arrival = new(2027, 1, 5);
        public Guid PhotoId { get; } = Guid.NewGuid();
        public List<string> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            var table = Commands.Count switch
            {
                1 => Row(1),
                2 => Row(bookingId, "BK-FIXTURE", customerId, "PENDING", arrival, arrival.AddDays(1),
                    arrival.ToDateTime(new(12, 0)), 120_000m, "UNPAID", DBNull.Value, DBNull.Value, DateTime.UtcNow,
                    DBNull.Value, new TimeOnly(10, 0), new TimeOnly(12, 0)),
                3 => Row(bookingId, Guid.NewGuid(), "Bắp Nhỏ", "DOG", Guid.NewGuid(), "PENDING", false),
                4 => Row(bookingId, DBNull.Value, PhotoId),
                _ => throw new InvalidOperationException(command.CommandText)
            };
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }

        private static DataTable Row(params object[] values)
        {
            var table = new DataTable();
            for (var i = 0; i < values.Length; i++)
                table.Columns.Add($"Column{i}", values[i] is DBNull ? typeof(object) : values[i].GetType());
            table.Rows.Add(values);
            return table;
        }
    }

    private sealed class PetPickerFixture : IActionFilter
    {
        public Guid BlockedId { get; } = Guid.NewGuid();
        public Guid CurrentlyStayingId { get; } = Guid.NewGuid();
        public Guid PendingId { get; } = Guid.NewGuid();

        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.Controller is not CustomerBookings controller ||
                context.ActionDescriptor is not ControllerActionDescriptor { ActionName: "New" }) return;
            var day = new DateOnly(2027, 1, 5);
            var slot = new TimedStay(day.ToDateTime(new(10, 0)), day.ToDateTime(new(12, 0)));
            var room = new RoomType { Id = Guid.NewGuid(), IsActive = true, IsPublished = true,
                TargetSpecies = "DOG", MaxWeightKg = 20, MaxSlotsPerRoom = 1, Name = "Phòng nhỏ" };
            controller.ViewData["RoomType"] = room;
            controller.ViewData["Pets"] = new[]
            {
                new Pet { Id = BlockedId, Name = "Bắp Nhỏ", Species = "DOG", WeightKg = 2 },
                new Pet { Id = CurrentlyStayingId, Name = "Mây", Species = "DOG", WeightKg = 3.5m }
            };
            controller.ViewData["PetStayNotices"] = new Dictionary<Guid, PetStayNotice>
            {
                [BlockedId] = new(PendingId, "BK-TRUNG", "PENDING", day, day, slot, true),
                [CurrentlyStayingId] = new(Guid.NewGuid(), "BK-HIENTAI", "CHECKED_IN", day.AddDays(-1), day, null, false)
            };
            context.Result = controller.View("~/Areas/Customer/Views/Bookings/New.cshtml", new StayBookingForm
            {
                RoomTypeId = room.Id, From = day, To = day, DropOff = new(11, 0), PickUp = new(14, 0),
                SubmissionKey = new string('A', 24), PetIds = [BlockedId]
            });
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }

    [Fact]
    public async Task StaySearchUsesOneFormWithArrivalAndDepartureTimes()
    {
        await using var host = new AuthHost(services =>
            services.Replace(ServiceDescriptor.Singleton<IPublicRoomCatalogReader>(new EmptyRoomCatalog())));
        using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/Stay/Search");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var form = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain("booking-stay-modes", form);
        Assert.DoesNotContain("Theo giờ / 24 giờ", form);
        Assert.Contains("name=\"dropOff\" type=\"time\"", form);
        Assert.Contains("name=\"pickUp\" type=\"time\"", form);
        Assert.Contains("Từ 24 giờ, tính theo giá ngày", form);

        using var hourly = await browser.Send(HttpMethod.Get, "/Stay/Search?mode=hourly");
        Assert.Equal(HttpStatusCode.OK, hourly.StatusCode);
    }

    private sealed class EmptyRoomCatalog : IPublicRoomCatalogReader
    {
        public Task<PublicCatalogPage> List(string? species, int page, int size, CancellationToken ct) =>
            Task.FromResult(new PublicCatalogPage([], 0, page, size, species));
        public Task<PublicRoomDetail?> Detail(string slug, DateOnly? date, CancellationToken ct) =>
            Task.FromResult<PublicRoomDetail?>(null);
        public Task<PublicRoomDetail?> ById(Guid id, DateOnly? date, CancellationToken ct) =>
            Task.FromResult<PublicRoomDetail?>(null);
        public Task<PublicRoomDetail?> Preview(InventoryActor actor, Guid id, DateOnly? date, CancellationToken ct) =>
            Task.FromResult<PublicRoomDetail?>(null);
        public Task<RoomTypeConstraints?> Constraints(Guid id, CancellationToken ct) =>
            Task.FromResult<RoomTypeConstraints?>(null);
    }

    [Theory]
    [InlineData(typeof(BookingActionsController), "Terms", "/Customer/Bookings/{id:guid}/Terms")]
    [InlineData(typeof(StayController), "Search", "/Stay/Search")]
    [InlineData(typeof(CustomerBookings), "Index", "/Customer/Bookings")]
    [InlineData(typeof(CustomerBookings), "Quote", "/Customer/Bookings/Quote")]
    [InlineData(typeof(CustomerBookings), "Create", "/Customer/Bookings")]
    [InlineData(typeof(AdminBookings), "Confirm", "/Admin/Bookings/{id:guid}/Confirm")]
    [InlineData(typeof(AdminBookings), "Reject", "/Admin/Bookings/{id:guid}/Reject")]
    [InlineData(typeof(AdminBookings), "Reassign", "/Admin/Bookings/{id:guid}/Reassign")]
    [InlineData(typeof(StaffBookings), "Index", "/Staff/Bookings")]
    public void BookingRoutesAreExplicitAndStable(Type controller, string action, string route)
    {
        var method = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Single(x => x.Name == action);
        Assert.Contains(method.GetCustomAttributes<HttpMethodAttribute>(), x => x.Template == route);
    }

    [Theory]
    [InlineData(typeof(CustomerBookings), "CUSTOMER")]
    [InlineData(typeof(AdminBookings), "ADMIN")]
    [InlineData(typeof(StaffBookings), "STAFF")]
    public void BookingRolesAreServerEnforced(Type controller, string role)
    {
        var authorize = Assert.Single(controller.GetCustomAttributes<AuthorizeAttribute>());
        Assert.Equal(role, authorize.Roles);
        if (role != "STAFF")
            Assert.Contains(controller.GetCustomAttributes<AutoValidateAntiforgeryTokenAttribute>(), _ => true);
    }

    [Fact]
    public void BookingMutationsRequirePostAndNeverExposeAdminActionsToCustomer()
    {
        var customer = typeof(CustomerBookings).GetMethod("Create")!;
        Assert.NotNull(customer.GetCustomAttribute<HttpPostAttribute>());
        Assert.Null(typeof(CustomerBookings).GetMethod("Confirm"));
        Assert.NotNull(typeof(AdminBookings).GetMethod("Reassign")!.GetCustomAttribute<HttpPostAttribute>());
    }

    [Theory]
    [InlineData(nameof(BookingActionsController.Preview), "CUSTOMER")]
    [InlineData(nameof(BookingActionsController.Submit), "CUSTOMER")]
    [InlineData(nameof(BookingActionsController.Decision), "ADMIN")]
    [InlineData(nameof(BookingActionsController.TimeFee), "ADMIN")]
    [InlineData(nameof(BookingActionsController.Refund), "ADMIN")]
    [InlineData(nameof(BookingActionsController.RefundDecision), "ADMIN")]
    public void ConsumerBookingMutationsAreProtected(string action, string role)
    {
        var controller = typeof(BookingActionsController);
        var method = controller.GetMethod(action)!;
        Assert.NotNull(controller.GetCustomAttribute<AutoValidateAntiforgeryTokenAttribute>());
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.Equal(role, method.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
    }

    [Fact]
    public async Task QuotePostsPerPetServiceAndRendersTheFullPriceBeforeConsent()
    {
        var fixture = new ConsumerQuoteFixture();
        await using var host = new AuthHost(services =>
            services.Configure<MvcOptions>(options => options.Filters.Add(fixture)));
        using var browser = host.Browser();
        await browser.Login();
        var token = await browser.Csrf("/Customer/Bookings/New");
        var key = $"{fixture.Pet:N}:{fixture.Addon:N}";
        using var response = await browser.Send(HttpMethod.Post, "/Customer/Bookings/Quote", new()
        {
            ["RoomTypeId"] = fixture.Room.ToString(), ["From"] = "2027-01-05", ["To"] = "2027-01-07",
            ["PetIds"] = fixture.Pet.ToString(), ["SubmissionKey"] = new string('A', 24),
            ["AddonKeys"] = key, [$"Quantities[{key}]"] = "2", [$"ServiceDates[{key}]"] = "2027-01-06",
            ["Promo"] = "MYPET", ["__RequestVerificationToken"] = token
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new AddonChoice(fixture.Pet, fixture.Addon, 2, new(2027, 1, 6)), Assert.Single(fixture.Options!.Addons));
        Assert.Equal("MYPET", fixture.Options.Promo);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Tắm · Mochi", html);
        Assert.Contains("Ưu đãi dự kiến · MYPET", html);
        var terms = html.IndexOf("class=\"booking-review-terms\"", StringComparison.Ordinal);
        var details = html.IndexOf("<summary>Chính sách áp dụng cho đặt chỗ này", StringComparison.Ordinal);
        var consent = html.IndexOf("name=\"PriceAccepted\"", StringComparison.Ordinal);
        Assert.True(terms >= 0 && details > terms && consent > details);
        var visibleTerms = html[terms..details];
        Assert.Contains("Tiền cọc", visibleTerms);
        Assert.Contains("252.000", visibleTerms);
        Assert.Contains("trước khi gửi bé", visibleTerms);
        Assert.Contains("Đổi lịch hoặc hủy", visibleTerms);
        Assert.Contains("Phụ thu và dịch vụ thêm", visibleTerms);
        Assert.Contains("href=\"/Policies/LODGE/v1.0\"", html);
        Assert.DoesNotContain("· v1.0", html);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangePreviewShowsSupportForBlockedRequestsAndConsentForValidAlternatives(bool blocked)
    {
        await using var host = new AuthHost(services =>
            services.Configure<MvcOptions>(options => options.Filters.Add(new ChangePreviewFixture(blocked))));
        using var browser = host.Browser();
        await browser.Login();
        var id = Guid.NewGuid();
        var path = $"/Customer/Bookings/{id}/Changes";
        using var response = await browser.Send(HttpMethod.Post, $"{path}/Preview", new()
        {
            ["Kind"] = "DATE_CHANGE", ["From"] = "2027-01-16", ["To"] = "2027-01-18",
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/ForgotPassword")
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        if (blocked)
        {
            Assert.Contains("Lịch và chi phí hiện tại vẫn áp dụng.", html);
            Assert.Contains("href=\"/Contact\"", html);
            Assert.DoesNotContain($"action=\"{path}\"", html);
            Assert.DoesNotContain("name=\"fingerprint\"", html);
        }
        else
        {
            Assert.Contains($"action=\"{path}\"", html);
            Assert.Contains("Tổng dự kiến sau thay đổi", html);
            Assert.Contains("name=\"fingerprint\"", html);
        }
    }

    [Fact]
    public async Task CancellationPreviewDisplaysStructuredReasonsAndASeparateConfirmation()
    {
        await using var host = new AuthHost(services =>
            services.Configure<MvcOptions>(options => options.Filters.Add(new ChangePreviewFixture(blocked: false))));
        using var browser = host.Browser();
        await browser.Login();
        var id = Guid.NewGuid();
        using var response = await browser.Send(HttpMethod.Post, $"/Customer/Bookings/{id}/Changes/Preview", new()
        {
            ["Kind"] = "CANCELLATION",
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/ForgotPassword")
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("name=\"reasonChoice\"", html);
        Assert.Contains("value=\"other\">Khác", html);
        Assert.Contains("Gửi yêu cầu hủy", html);
    }

    private sealed class ChangePreviewFixture(bool blocked) : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.Controller is not BookingActionsController controller ||
                context.ActionDescriptor is not ControllerActionDescriptor { ActionName: nameof(BookingActionsController.Preview) }) return;
            var id = Assert.IsType<Guid>(context.ActionArguments["id"]);
            var input = Assert.IsType<StayChangeInput>(context.ActionArguments["input"]);
            var preview = new StayChangePreview(id, input, 800_000, 900_000, new(2027, 1, 5), new(2027, 1, 7),
                null, null, "Đổi lịch", blocked ? "Ngày dịch vụ cũ không nằm trong lịch mới." : null, new string('A', 64), null);
            context.Result = controller.View("~/Areas/Customer/Views/Bookings/ChangePreview.cshtml",
                new BookingChangeReview(preview, new(800_000, 240_000, 240_000, 0, 0, 0)));
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }

    private sealed class ConsumerQuoteFixture : IActionFilter
    {
        public Guid Room { get; } = Guid.NewGuid();
        public Guid Pet { get; } = Guid.NewGuid();
        public Guid Addon { get; } = Guid.NewGuid();
        public QuoteOptions? Options { get; private set; }

        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.Controller is not CustomerBookings controller ||
                context.ActionDescriptor is not ControllerActionDescriptor { ActionName: "New" or "Quote" } action) return;
            if (action.ActionName == "Quote")
            {
                Assert.True(context.ModelState.IsValid);
                var form = Assert.IsType<StayBookingForm>(context.ActionArguments["form"]);
                Options = form.Options();
            }
            var from = new DateOnly(2027, 1, 5);
            var to = from.AddDays(2);
            var option = new AddonOption(Pet, Addon, "Tắm", "Tắm theo lịch", "PER_OCCURRENCE", 70_000, false);
            var quote = new StayQuote(Guid.NewGuid(), Room, "Phòng MyPet", from, to,
                [new(Pet, "Mochi", "DOG", 8, Guid.NewGuid(), 400_000, 400_000, false)], 840_000, new string('B', 64))
            {
                AddonOptions = [option],
                Addons = [new(option, 2, from.AddDays(1))],
                Promotion = new(Guid.NewGuid(), "MYPET", "Ưu đãi mẫu", "Áp dụng cho tiền phòng", 100_000, 1),
                Terms = new(new(14, 0), new(12, 0), [new("LODGE", "v1.0", "Điều kiện lưu trú")])
            };
            context.Result = controller.View("~/Areas/Customer/Views/Bookings/Review.cshtml",
                new StayBookingReviewPage(new() { From = from, To = to, RoomTypeId = Room, PetIds = [Pet] }, quote));
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }

    [Theory]
    [InlineData("Customer", "CUSTOMER")]
    [InlineData("Staff", "STAFF")]
    [InlineData("Admin", "ADMIN")]
    public async Task BookingListBindsFiltersAndPreservesThemAcrossPages(string area, string role)
    {
        await using var host = new AuthHost(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IAdminService>(new AdminReadStub()));
            services.Configure<MvcOptions>(options => options.Filters.Add(new BookingListFixture()));
        });
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        await browser.Login();
        var path = $"/{area}/Bookings";

        using var response = await browser.Send(HttpMethod.Get, path +
            "?q=Mochi+%26+Milo&status=CHECKED_IN&payment=DEPOSIT_PAID&from=2026-12-20&to=2026-12-21&pageSize=20&page=2");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains($"action=\"{path}\"", html);
        Assert.Contains("<strong>21–40</strong> trong <strong>42</strong>", html);
        Assert.Contains("aria-current=\"page\"", html);
        Assert.Contains(path + "?q=Mochi%20%26%20Milo&status=CHECKED_IN&payment=DEPOSIT_PAID" +
            "&from=2026-12-20&to=2026-12-21&pageSize=20&page=3#booking-results", html);
        Assert.Equal(area == "Admin", html.Contains("value=\"NEEDS_ATTENTION\"", StringComparison.Ordinal));

        using var invalid = await browser.Send(HttpMethod.Get, path + "?from=invalid");
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        Assert.Contains("Ngày lưu trú hoặc thông tin phân trang không hợp lệ.",
            WebUtility.HtmlDecode(await invalid.Content.ReadAsStringAsync()));
    }

    private sealed class BookingListFixture : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.Controller is not Controller controller || !context.ModelState.IsValid ||
                context.ActionDescriptor is not ControllerActionDescriptor { ControllerName: "Bookings", ActionName: "Index" } action)
                return;

            var query = Assert.IsType<BookingListQuery>(context.ActionArguments["query"]);
            Assert.Equal("Mochi & Milo", query.Q);
            Assert.Equal(2, query.Page);
            Assert.Equal(20, query.PageSize);
            var day = new DateOnly(2026, 12, 20);
            var bookings = Enumerable.Range(21, 20).Select(number =>
                new BookingView(Guid.NewGuid(), $"BK-{number}", Guid.Empty, "CHECKED_IN", day, day.AddDays(2),
                    350_000, "DEPOSIT_PAID", null, null, "R201", ["Mochi"], DateTime.UtcNow)).ToArray();
            context.Result = controller.View($"~/Areas/{action.RouteValues["area"]}/Views/Bookings/Index.cshtml",
                new BookingListPage(query, bookings, 42));
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
