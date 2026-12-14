using PetHotel.Infrastructure.Application.Pricing;
namespace PetHotel.Web.Areas.Admin.Models.Inventory;
public static class PricingForms
{
    public static RateInput Rate(this InventoryFields f,decimal typeMax,string prefix="")
    {
        var kind=f[prefix+"UpperBoundKind"];
        var max=kind switch{"TYPE_MAX"=>typeMax+.01m,"BELOW" or ""=>f.Number(prefix+"Max"),_=>throw new FormatException(prefix+"UpperBoundKind")};
        return new(f[prefix+"Name"],f.Number(prefix+"Min"),max,f.Number(prefix+"Base",true),f.OptionalNumber(prefix+"Shared",true),f.Check("ConfirmZero"),f["Reason"])
        { Hourly = f.OptionalNumber(prefix+"Hourly", true) };
    }
    public static RateInput Rate(this InventoryFields f,string prefix="")=>new(f[prefix+"Name"],f.Number(prefix+"Min"),f.Number(prefix+"Max"),f.Number(prefix+"Base",true),f.OptionalNumber(prefix+"Shared",true),f.Check("ConfirmZero"),f["Reason"])
    { Hourly = f.OptionalNumber(prefix+"Hourly", true) };
    public static SurchargeInput Surcharge(this InventoryFields f)=>new(f["Code"],f["Name"],f["Category"],f["Method"],f.OptionalNumber("Flat",true),f.OptionalNumber("Percent"),f.OptionalDay("From"),f.OptionalDay("To"),f.OptionalTime("Start"),f.OptionalTime("End"),f["Description"],f.Check("Listed"));
}
