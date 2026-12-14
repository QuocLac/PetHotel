using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Persistence.Bookings;

namespace PetHotel.Web.Models.Bookings;

public static class BookingLists
{
    public static async Task<BookingListPage> Read(Controller controller, SqlBookingService bookings,
        string role, Guid actor, BookingListQuery query, ILogger logger, CancellationToken ct)
    {
        if (!controller.ModelState.IsValid)
            return new(new(), [], 0, "Ngày lưu trú hoặc thông tin phân trang không hợp lệ.");

        try
        {
            return await bookings.List(role, actor, query, ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested &&
            error is SqlException or TimeoutException or OperationCanceledException)
        {
            logger.LogError(error, "Unable to load the {Role} booking list.", role);
            controller.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return new(query with { Page = 1 }, [], 0, "MyPet chưa tải được danh sách lưu trú. Vui lòng tải lại trang.");
        }
    }
}
