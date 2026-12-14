using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Models.Bookings;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Tests.Integration.Payments;

public sealed class InternalPaymentWebTests
{
    [Theory]
    [InlineData("CUSTOMER", "Customer")]
    [InlineData("STAFF", "Staff")]
    [InlineData("ADMIN", "Admin")]
    public async Task OverpaidBookingShowsTheAmountAndKeepsSettlementOpen(string role, string area)
    {
        var stub = new PaymentStub { BookingStatus = "CHECKED_IN", Received = 830_000 };
        await using var host = Host(role, stub);
        using var browser = host.Browser();
        await browser.Login();
        using var detail = await browser.Send(HttpMethod.Get, $"/{area}/Bookings/{stub.BookingId}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var html = WebUtility.HtmlDecode(await detail.Content.ReadAsStringAsync());
        Assert.Contains("Thu dư cần xử lý", html);
        Assert.Contains("80.000", html);
        Assert.Contains("MyPet đang đối chiếu khoản nhận dư hoặc phiếu hoàn.", html);
        Assert.DoesNotContain("Đã quyết toán đủ", html);
    }

    [Theory]
    [InlineData("CUSTOMER", "Customer", "Đến lịch đón bé", "Mở nhật ký và ảnh")]
    [InlineData("STAFF", "Staff", "Đến lịch bàn giao", "Mở ca chăm sóc")]
    [InlineData("ADMIN", "Admin", "Đến lịch bàn giao", "Mở hồ sơ chăm sóc")]
    public async Task BookingCareJourneyShowsEachPetAndTheScheduledHandoff(string role, string area, string heading, string action)
    {
        var now = DateTime.UtcNow;
        var bun = new BookingPetPreview(Guid.NewGuid(), "Bún", "DOG", null) { ItemId = Guid.NewGuid() };
        var mi = new BookingPetPreview(Guid.NewGuid(), "Mì", "DOG", null) { ItemId = Guid.NewGuid() };
        var updates = role switch
        {
            "CUSTOMER" => new BookingCareUpdate[] { new("FEEDING", "Đã ăn hết khẩu phần", now, true) },
            "STAFF" => [new("MEDICATION", "Ghi chú nội bộ của ca", now, false)],
            _ => []
        };
        var stub = new PaymentStub
        {
            BookingStatus = "CHECKED_IN",
            PlannedPickUp = new(17, 30),
            CarePets = [new(bun, now.AddHours(-2), now.AddHours(-1), "CHECKED_OUT", []),
                new(mi, now.AddHours(-2), null, "CHECKED_IN", updates)]
        };
        await using var host = Host(role, stub);
        using var browser = host.Browser();
        await browser.Login();
        var bookingPath = $"/{area}/Bookings/{stub.BookingId}";
        using var detail = await browser.Send(HttpMethod.Get, bookingPath + "/Journey");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var html = WebUtility.HtmlDecode(await detail.Content.ReadAsStringAsync());
        Assert.Contains("Hành trình của bé", html);
        Assert.Contains(heading, html);
        Assert.Contains("17:30", html);
        Assert.Contains("data-care-clock data-target=", html);
        Assert.Contains($"stay-pet-{bun.ItemId:N}", html);
        Assert.Contains($"stay-pet-{mi.ItemId:N}", html);
        Assert.Contains($"/{area}/Bookings/{stub.BookingId}/Care/{mi.ItemId}", html);
        Assert.Contains(action, html);
        Assert.Contains("Đã bàn giao", html);
        Assert.Contains("Đang lưu trú", html);
        if (role == "CUSTOMER") Assert.Contains("Đã ăn hết khẩu phần", html);
        if (role == "STAFF") Assert.Contains("Ghi chú nội bộ của ca", html);
        else Assert.DoesNotContain("Ghi chú nội bộ của ca", html);
        Assert.Equal(role == "STAFF", html.Contains($"/Staff/Bookings/{stub.BookingId}/Checkout/{mi.ItemId}"));
        using var booking = await browser.Send(HttpMethod.Get, bookingPath);
        Assert.Equal(HttpStatusCode.OK, booking.StatusCode);
        Assert.DoesNotContain("data-stay-journey", await booking.Content.ReadAsStringAsync());
        var otherArea = area == "Customer" ? "Staff" : "Customer";
        using var forbidden = await browser.Send(HttpMethod.Get, $"/{otherArea}/Bookings/{stub.BookingId}/Journey");
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
    }

    [Theory]
    [InlineData("CUSTOMER", "Customer", "Transfer")]
    [InlineData("STAFF", "Staff", "Cash")]
    public async Task BookingPaymentPostChecksRoleAndAntiforgeryAndBindsReceipt(string role, string area, string method)
    {
        var stub = new PaymentStub();
        await using var host = Host(role, stub);
        using var browser = host.Browser();
        await browser.Login();
        var form = new Dictionary<string, string>
        {
            ["requestId"] = Guid.NewGuid().ToString(),
            ["method"] = method,
            ["amount"] = "120000",
            ["deposit"] = "true"
        };
        if (method == "Cash") form["cashReceived"] = "true";
        else form["reference"] = "FT-3425";
        var url = $"/{area}/Bookings/{stub.BookingId}";
        using var detail = await browser.Send(HttpMethod.Get, url);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var html = WebUtility.HtmlDecode(await detail.Content.ReadAsStringAsync());
        Assert.Contains(method == "Cash" ? "Quyết toán lưu trú" : "Còn phải trả", html);
        Assert.DoesNotContain("Mô phỏng · ngoài số dư thực", html);
        Assert.DoesNotContain("PAY-001", html);
        using var missingToken = await browser.Send(HttpMethod.Post, url + "/Payments", form);
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        Assert.Null(stub.Recorded);

        form["__RequestVerificationToken"] = await browser.Csrf(url);
        using var posted = await browser.Send(HttpMethod.Post, url + "/Payments", form);
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Equal(url + "#booking-payment", posted.Headers.Location!.OriginalString);
        Assert.Equal(new PaymentActor(host.Accounts.User.Id, role), stub.Actor);
        Assert.Equal(new RecordPayment(Guid.Parse(form["requestId"]), Enum.Parse<ReceiptMethod>(method), 120_000, true,
            form.GetValueOrDefault("reference"), method == "Cash"), stub.Recorded);
        var otherArea = area == "Customer" ? "Staff" : "Customer";
        using var forbidden = await browser.Send(HttpMethod.Post, $"/{otherArea}/Bookings/{stub.BookingId}/Payments", form);
        Assert.Equal(HttpStatusCode.Redirect, forbidden.StatusCode);
        Assert.Contains("AccessDenied", forbidden.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task BookingPaymentHistoryPaginatesWithoutChangingTheBalance()
    {
        var stub = new PaymentStub { HistoryCount = 12, SandboxHistory = false };
        await using var host = Host("CUSTOMER", stub);
        using var browser = host.Browser();
        await browser.Login();
        var path = $"/Customer/Bookings/{stub.BookingId}";

        using var first = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstHtml = WebUtility.HtmlDecode(await first.Content.ReadAsStringAsync());
        Assert.Contains("Giao dịch của kỳ lưu trú (12)", firstHtml);
        Assert.Contains("PAY-001", firstHtml);
        Assert.DoesNotContain("PAY-011", firstHtml);
        Assert.Contains(path + "?paymentPage=2#booking-payment-history", firstHtml);

        using var second = await browser.Send(HttpMethod.Get, path + "?paymentPage=2");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondHtml = WebUtility.HtmlDecode(await second.Content.ReadAsStringAsync());
        Assert.Contains("PAY-011", secondHtml);
        Assert.DoesNotContain("PAY-001", secondHtml);
        Assert.Contains("id=\"booking-payment-history\" open=\"open\"", secondHtml);
        var outstanding = $@"<span>Còn phải trả</span>\s*<strong>{Regex.Escape(BookingDisplay.Money(750_000))}</strong>";
        Assert.Matches(outstanding, firstHtml);
        Assert.Matches(outstanding, secondHtml);

        using var invalid = await browser.Send(HttpMethod.Get, path + "?paymentPage=1&paymentPage=2");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaffStatementShowsNightlyRatesAndOnlyShowsServicePanelWhenThereAreServices(bool hasServices)
    {
        var stub = new PaymentStub
        {
            Charges = [
                new("Tiền phòng", "Bún", 2, 320_000, 640_000, "ROOM_BASE"),
                new("Tiền phòng (ở chung)", "Mì", 2, 140_000, 280_000, "ROOM_SHARED_PET"),
                ..(hasServices ? new StayChargeRow[] { new("Tắm", "Mì", 1, 70_000, 70_000, "ADDON_SERVICE") } : [])
            ],
            Addons = hasServices ? [new(new BookingAddonItem { Id = Guid.NewGuid(), ServiceNameSnapshot = "Tắm" }, "Mì")] : []
        };
        await using var host = Host("STAFF", stub);
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, $"/Staff/Bookings/{stub.BookingId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Giá phòng · Bún", html);
        Assert.Contains($"2 đêm × {BookingDisplay.Money(320_000)}/đêm", html);
        Assert.Contains("Phần ở chung · Mì", html);
        Assert.Contains($"2 đêm × {BookingDisplay.Money(140_000)}/đêm", html);
        Assert.Equal(hasServices, html.Contains("id=\"booking-actions\"", StringComparison.Ordinal));
        if (hasServices) Assert.Contains($"1 × {BookingDisplay.Money(70_000)}</p>", html);
    }

    [Fact]
    public async Task ConfirmedBookingShowsDepositFirstAndDefaultsToDepositPurpose()
    {
        var stub = new PaymentStub { BookingStatus = "CONFIRMED" };
        await using var host = Host("CUSTOMER", stub);
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, $"/Customer/Bookings/{stub.BookingId}");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Cọc cần thanh toán", html);
        Assert.Contains(BookingDisplay.Money(120_000), html);
        Assert.Contains("Còn lại sau khi đủ cọc", html);
        Assert.Contains(BookingDisplay.Money(630_000), html);
        Assert.Contains("value=\"true\" selected=\"selected\">Đặt cọc", html);
        Assert.Contains("liên hệ MyPet", html);
    }

    [Theory]
    [InlineData("Customer", "CUSTOMER")]
    [InlineData("Staff", "STAFF")]
    [InlineData("Admin", "ADMIN")]
    public async Task EachRoleSeesTheSameDepositMilestoneWithItsOwnNextAction(string area, string role)
    {
        var stub = new PaymentStub { BookingStatus = "CONFIRMED", Pending = 120_000 };
        await using var host = Host(role, stub);
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, $"/{area}/Bookings/{stub.BookingId}");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Tiến trình giao dịch", html);
        Assert.Contains("Xác nhận đơn", html);
        Assert.Contains("Cọc chờ đối soát", html);
        Assert.Contains("aria-current=\"step\"", html);
        Assert.Equal(role == "ADMIN", html.Contains("Mở đối soát", StringComparison.Ordinal));
        Assert.Equal(role != "ADMIN", html.Contains("Khoản đã khai báo đang chờ MyPet xác nhận.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ConfirmedBookingWithoutDepositDisplaysTheRemainingAmount()
    {
        var stub = new PaymentStub { BookingStatus = "CONFIRMED", RequiredDeposit = 0 };
        await using var host = Host("CUSTOMER", stub);
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, $"/Customer/Bookings/{stub.BookingId}");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches($@"<span>Còn phải trả</span>\s*<strong>{Regex.Escape(BookingDisplay.Money(750_000))}</strong>", html);
        Assert.DoesNotContain("Cọc cần thanh toán", html);
    }

    [Fact]
    public void ConfirmedGatewayDepositMovesTheOrderTimelineForward()
    {
        var id = Guid.NewGuid();
        var deposit = new VnPaySandboxPayment { Id = Guid.NewGuid(), BookingId = id, Amount = 120_000m,
            Purpose = "DEPOSIT", Status = "SUCCEEDED" };
        var panel = new BookingPaymentsPanel(new(id, new(400_000, 120_000, 0, 0, 0, 0),
            false, false, true, true, false, []) { BookingStatus = "CONFIRMED" }, "Customer")
        {
            OnlinePayments = [OnlinePaymentDisplay.ForOrder(deposit, DateTime.UtcNow, true)]
        };
        Assert.Equal(120_000m, panel.Balance.Received);
        Assert.Equal(280_000m, panel.Balance.Outstanding);
        Assert.Equal("done", PaymentJourney.For(panel).Steps[1].State);
        Assert.Equal(0m, panel.Payment.Balance.Received);
    }

    [Fact]
    public void UnifiedBookingBalanceDoesNotCountOnlineHistoryTwice()
    {
        var id = Guid.NewGuid();
        var deposit = new VnPaySandboxPayment { Id = Guid.NewGuid(), BookingId = id, Amount = 120_000m,
            Purpose = "DEPOSIT", Status = "SUCCEEDED" };
        var payment = new BookingPaymentView(id, new(400_000, 120_000, 120_000, 0, 0, 0),
            false, false, false, true, false, [])
        { BookingStatus = "CONFIRMED", IncludesOnlineReceipts = true };
        var panel = new BookingPaymentsPanel(payment, "Customer")
        {
            OnlinePayments = [OnlinePaymentDisplay.ForOrder(deposit, DateTime.UtcNow, true)]
        };
        Assert.Equal(120_000m, panel.Balance.Received);
        Assert.Equal(280_000m, panel.Balance.Outstanding);
        Assert.Equal("done", PaymentJourney.For(panel).Steps[1].State);
    }

    [Fact]
    public void StagingOnlineHoldDoesNotShowDepositAsCompletedBeforeLedgerIntegration()
    {
        var id = Guid.NewGuid();
        var deposit = new VnPaySandboxPayment { Id = Guid.NewGuid(), BookingId = id, Amount = 120_000m,
            Purpose = "DEPOSIT", Status = "SUCCEEDED" };
        var payment = new BookingPaymentView(id, new(400_000, 120_000, 0, 0, 0, 0),
            false, false, false, true, false, [])
        { BookingStatus = "CONFIRMED", HasOnlineSettlementHold = true };
        var panel = new BookingPaymentsPanel(payment, "Customer")
        {
            OnlinePayments = [OnlinePaymentDisplay.ForOrder(deposit, DateTime.UtcNow, true)]
        };
        var journey = PaymentJourney.For(panel);
        Assert.NotEqual("done", journey.Steps[1].State);
        Assert.Contains("Vui lòng không thanh toán lại", journey.Next);
        Assert.Equal("#booking-payment-history", journey.Href);
    }

    [Fact]
    public void CancelledStayShowsRefundProgressAndClosesHandoverPath()
    {
        var payment = new BookingPaymentView(Guid.NewGuid(), new(920_000, 276_000, 276_000, 276_000, 0, 0),
            false, false, false, false, false, []) { BookingStatus = "CANCELLED" };
        var journey = PaymentJourney.For(new(payment, "Customer"));
        Assert.Collection(journey.Steps, closed => Assert.Equal("closed", closed.State),
            refund => { Assert.Equal("Hoàn tiền", refund.Title); Assert.Equal("done", refund.State); });
        Assert.Equal("#booking-refunds", journey.Href);
    }

    [Fact]
    public async Task AdminCanOpenReviewQueueAndConfirmTransferWithMvcForm()
    {
        var stub = new PaymentStub();
        await using var host = Host("ADMIN", stub);
        using var browser = host.Browser();
        await browser.Login();
        using var page = await browser.Send(HttpMethod.Get, "/Admin/Payments");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());
        Assert.Contains("Chuyển khoản lưu trú", html);
        Assert.Contains("Thanh toán trực tuyến", html);
        Assert.Contains("FT-3425", html);
        Assert.Contains("Xác nhận tiền đã vào", html);

        var url = $"/Admin/Payments/{stub.BookingId}/{stub.Entry.Id}/Review";
        using var review = await browser.Send(HttpMethod.Post, url, new()
        {
            ["decision"] = "approve",
            ["statementMatched"] = "true",
            ["__RequestVerificationToken"] = await browser.Csrf("/Admin/Payments")
        });
        Assert.Equal(HttpStatusCode.Redirect, review.StatusCode);
        Assert.Equal("/Admin/Payments", review.Headers.Location!.OriginalString);
        Assert.Equal(new ReviewTransfer(true, true, null), stub.Reviewed);
    }

    [PaymentBrowserFact]
    public async Task ChromiumCanConfirmCashFromTheStaffBookingOnMobile()
    {
        var stub = new PaymentStub();
        await using var host = Host("STAFF", stub);
        host.UseKestrel(0);
        using var client = host.CreateClient();
        var address = new UriBuilder(client.BaseAddress!) { Host = "127.0.0.1" }.Uri;
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "PetHotel.slnx")))
            root = Path.GetDirectoryName(root);
        Assert.NotNull(root);

        var start = new ProcessStartInfo("node")
        {
            WorkingDirectory = Path.Combine(root, "tests", "e2e"), UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add("payment-cash-smoke.cjs");
        start.ArgumentList.Add(address.GetLeftPart(UriPartial.Authority));
        start.ArgumentList.Add($"/Staff/Bookings/{stub.BookingId}");
        using var process = Process.Start(start);
        Assert.NotNull(process);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try { await process.WaitForExitAsync(timeout.Token); }
        finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        Assert.True(process.ExitCode == 0, await stdout + Environment.NewLine + await stderr);
        Assert.Equal(120_000, stub.Recorded?.Amount);
        Assert.True(stub.Recorded?.CashReceived);
    }

    private static AuthHost Host(string role, PaymentStub stub)
    {
        var host = new AuthHost(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IPaymentService>(stub));
            services.Replace(ServiceDescriptor.Singleton<IAdminService>(new AdminReadStub()));
            services.Configure<MvcOptions>(options => options.Filters.Add(new BookingFixture(stub)));
        });
        host.Accounts.User = host.Accounts.User with { Role = role };
        return host;
    }

    private sealed class BookingFixture(PaymentStub stub) : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.Controller is not Controller controller || context.ActionDescriptor is not ControllerActionDescriptor action)
                return;
            var isJourney = action is { ControllerName: "StayJourney", ActionName: "Index" };
            var isDetail = action is { ControllerName: "Bookings", ActionName: "Detail" };
            action.RouteValues.TryGetValue("area", out var declaredArea);
            var area = isJourney ? context.RouteData.Values["area"]?.ToString() : declaredArea;
            if ((!isJourney && !isDetail) || area is not ("Customer" or "Staff" or "Admin") ||
                (isJourney && !context.HttpContext.User.IsInRole(area.ToUpperInvariant())) ||
                (isDetail && !BookingPaymentsPanel.IsHistoryQuery(context.HttpContext.Request.Query))) return;

            var day = stub.CarePets.Count > 0 ? DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)) : new DateOnly(2026, 11, 22);
            if (stub.Charges.Count > 0)
                controller.ViewData["BookingActions"] = new StayChangePanel(stub.BookingId, "BK-3425", "CHECKED_IN",
                    day, day.AddDays(2), null, null, stub.Balance, [], stub.Addons, stub.Charges, [], [], []);
            var booking = new BookingView(stub.BookingId, "BK-3425", Guid.Empty, stub.BookingStatus ?? "CHECKED_IN", day, day.AddDays(2),
                stub.Balance.Total, "DEPOSIT_PENDING", null, null, "R201", ["Mochi"], DateTime.UtcNow)
                { PickUp = stub.PlannedPickUp };
            context.Result = isJourney
                ? controller.View("~/Views/Shared/StayCare/Journey.cshtml", new StayJourneyPage(new(booking, stub.CarePets), area))
                : controller.View($"~/Areas/{area}/Views/Bookings/Detail.cshtml", booking);
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }

    private sealed class PaymentBrowserFactAttribute : FactAttribute
    {
        public PaymentBrowserFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("PETHOTEL_PAY01_BROWSER") != "1")
                Skip = "Set PETHOTEL_PAY01_BROWSER=1 to run the focused Chromium cash-flow check.";
        }
    }

    private sealed class PaymentStub : IPaymentService
    {
        public Guid BookingId { get; } = Guid.NewGuid();
        public PaymentEntry Entry { get; } = new(Guid.NewGuid(), "PAY-3425", 120_000, "DEPOSIT", "BANK_TRANSFER_VERIFIED",
            "PENDING_REVIEW", "MANUAL", "FT-3425", DateTime.UtcNow, null, null);
        public RecordPayment? Recorded { get; private set; }
        public PaymentActor? Actor { get; private set; }
        public ReviewTransfer? Reviewed { get; private set; }
        public int HistoryCount { get; init; } = 1;
        public bool SandboxHistory { get; init; } = true;
        public IReadOnlyList<StayChargeRow> Charges { get; init; } = [];
        public IReadOnlyList<StayAddonRow> Addons { get; init; } = [];
        public IReadOnlyList<BookingCarePet> CarePets { get; init; } = [];
        public TimeOnly? PlannedPickUp { get; init; }
        public string? BookingStatus { get; init; }
        public decimal Pending { get; init; }
        public decimal Received { get; init; }
        public decimal RequiredDeposit { get; init; } = 120_000;
        public PaymentBalance Balance => new(Charges.Count > 0 ? Charges.Sum(line => line.Total) : 750_000, RequiredDeposit, Received, 0, Pending, Pending);

        public Task<BookingPaymentView?> GetAsync(PaymentActor actor, Guid bookingId, CancellationToken ct = default) =>
            Task.FromResult<BookingPaymentView?>(new(bookingId, Balance,
                false, actor.Role == "STAFF", true, true, false,
                Enumerable.Range(1, HistoryCount).Select(number =>
                    Entry with { Code = $"PAY-{number:D3}", Mode = SandboxHistory ? "SANDBOX" : "MANUAL", Status = "SUCCEEDED" }).ToArray())
            {
                BookingStatus = BookingStatus
            });

        public Task<TransferQueue?> GetTransfersAsync(PaymentActor actor, int page, CancellationToken ct = default) =>
            Task.FromResult<TransferQueue?>(new(page, false, [new(BookingId, "BK-3425", "Nguyễn Thu Hà", Entry)]));

        public Task<PaymentResult> RecordAsync(PaymentActor actor, Guid bookingId, RecordPayment request, CancellationToken ct = default)
        {
            Assert.Equal(BookingId, bookingId);
            Actor = actor;
            Recorded = request;
            return Task.FromResult(new PaymentResult(PaymentOutcome.Saved));
        }

        public Task<PaymentResult> ReviewAsync(PaymentActor actor, Guid bookingId, Guid paymentId, ReviewTransfer request, CancellationToken ct = default)
        {
            Assert.Equal(BookingId, bookingId);
            Assert.Equal(Entry.Id, paymentId);
            Reviewed = request;
            return Task.FromResult(new PaymentResult(PaymentOutcome.Saved));
        }
    }
}
