using PetHotel.Infrastructure.Application.Inventory;

namespace PetHotel.Tests.Unit.Inventory;

public sealed class InventoryWorkspacePresentationTests
{
    [Theory]
    [InlineData(0,20,1)]
    [InlineData(1,20,1)]
    [InlineData(20,20,1)]
    [InlineData(21,20,2)]
    [InlineData(40,20,2)]
    [InlineData(41,20,3)]
    [InlineData(51,50,2)]
    public void ServerPageCountDistinguishesEmptyExactAndFollowingPages(int total,int size,int expected)
    {
        var page=new WorkspacePage<string>([],total,1,size);
        Assert.Equal(expected,page.Pages);
        Assert.Equal(total,page.Total);
    }

    [Fact]
    public void SearchTrimsOuterSpaceWithoutChangingVietnameseOrLiteralPatternCharacters()
    {
        Assert.Null(InventoryWorkspaceQueries.Search(null));
        Assert.Null(InventoryWorkspaceQueries.Search("   "));
        Assert.Equal("Phòng Mèo – Bệ Cửa Sổ",InventoryWorkspaceQueries.Search("  Phòng Mèo – Bệ Cửa Sổ  "));
        Assert.Equal("A_%[x]'",InventoryWorkspaceQueries.Search(" A_%[x]' "));
    }

    [Fact]
    public void SearchAcceptsExactLengthAndRejectsOverlongOrControlCharacters()
    {
        Assert.Equal(new string('a',150),InventoryWorkspaceQueries.Search(new string('a',150)));
        Assert.Throws<ArgumentException>(()=>InventoryWorkspaceQueries.Search(new string('a',151)));
        foreach(var control in new[]{'\0','\t','\r','\n','\u007f'})
            Assert.Throws<ArgumentException>(()=>InventoryWorkspaceQueries.Search("Phòng"+control+"A"));
    }

    [Theory]
    [InlineData(null,true)]
    [InlineData("DOG",true)]
    [InlineData("CAT",true)]
    [InlineData("BIRD",false)]
    [InlineData("dog",false)]
    [InlineData("",false)]
    public void SpeciesFilterAcceptsOnlyAbsentDogOrCat(string? value,bool expected)=>Assert.Equal(expected,InventoryWorkspaceQueries.Species(value));

    [Theory]
    [InlineData(null,true)]
    [InlineData("AVAILABLE",true)]
    [InlineData("CLEANING",true)]
    [InlineData("MAINTENANCE",true)]
    [InlineData("OUT_OF_SERVICE",true)]
    [InlineData("VACANT",false)]
    [InlineData("CHECKED_IN",false)]
    [InlineData("available",false)]
    [InlineData("",false)]
    public void RoomFilterUsesOperationalStateRatherThanBookingVacancy(string? value,bool expected)=>Assert.Equal(expected,InventoryWorkspaceQueries.RoomStatus(value));

    [Theory]
    [InlineData(null,true)]
    [InlineData("SCHEDULED",true)]
    [InlineData("IN_PROGRESS",true)]
    [InlineData("COMPLETED",true)]
    [InlineData("CANCELLED",true)]
    [InlineData("AVAILABLE",false)]
    [InlineData("DONE",false)]
    [InlineData("scheduled",false)]
    [InlineData("",false)]
    public void MaintenanceFilterAcceptsOnlyPersistedLifecycleStates(string? value,bool expected)=>Assert.Equal(expected,InventoryWorkspaceQueries.BlockStatus(value));
}
