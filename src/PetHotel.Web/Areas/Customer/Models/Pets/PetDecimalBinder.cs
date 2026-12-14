using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace PetHotel.Web.Areas.Customer.Models.Pets;

// Native HTML number inputs submit a dot decimal regardless of the Windows/HTTP culture.
// Local to PET; no global MVC/AUTH/model-binding policy is modified.
public sealed class PetDecimalBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var value = context.ValueProvider.GetValue(context.ModelName);
        if (value == ValueProviderResult.None) { context.Result = ModelBindingResult.Success(null); return Task.CompletedTask; }
        context.ModelState.SetModelValue(context.ModelName, value);
        if (string.IsNullOrWhiteSpace(value.FirstValue)) context.Result = ModelBindingResult.Success(null);
        else if (value.Length == 1 && decimal.TryParse(value.FirstValue, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                     CultureInfo.InvariantCulture, out var parsed)) context.Result = ModelBindingResult.Success(parsed);
        else context.ModelState.TryAddModelError(context.ModelName, "Nhập cân nặng bằng số, dùng dấu chấm cho phần thập phân.");
        return Task.CompletedTask;
    }
}
