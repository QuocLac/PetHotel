using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace PetHotel.Web.Areas.Admin.Models.Business;

public sealed class InvariantDecimalBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var value = context.ValueProvider.GetValue(context.ModelName);
        if (value == ValueProviderResult.None) return Task.CompletedTask;
        context.ModelState.SetModelValue(context.ModelName, value);
        if (value.Length == 1 && TryParse(value.FirstValue, out var amount))
            context.Result = ModelBindingResult.Success(amount);
        else if (value.Length == 1 && string.IsNullOrEmpty(value.FirstValue) && context.ModelType == typeof(decimal?))
            context.Result = ModelBindingResult.Success(null);
        else
            context.ModelState.TryAddModelError(context.ModelName, "Nhập một số hợp lệ.");
        return Task.CompletedTask;
    }

    public static bool TryParse(string? value, out decimal amount) => decimal.TryParse(value,
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);
}
