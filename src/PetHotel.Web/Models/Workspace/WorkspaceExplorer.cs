using PetHotel.Web.Navigation;

namespace PetHotel.Web.Models.Workspace;

public sealed record WorkspaceSearchPage(string Query, string Role, IReadOnlyList<ModuleDestination> Items,
    int Total, int Page, int PageSize = 12,string SearchPath="/Workspace/Search")
{
    public int TotalPages => Math.Max(1, (Total + PageSize - 1) / PageSize);
    public string Url(int page) => SearchPath+"?q=" + Uri.EscapeDataString(Query) + "&page=" + page;
}

public sealed record WorkspaceModulePage(ModuleDestination Module, string Role,
    IReadOnlyList<WorkspaceLink> LiveTools)
{
    public string TemplateKind => Module.FeatureId switch
    {
        "INV-02" or "PUB-02" or "SEARCH-01" => "lodging",
        var id when id.StartsWith("BOOK-", StringComparison.Ordinal) => "lodging",
        var id when id.StartsWith("CARE-", StringComparison.Ordinal) => "care",
        "SEARCH-02" => "care",
        var id when id.StartsWith("PAY-", StringComparison.Ordinal) => "finance",
        "PUB-03" or "PROMO-01" => "finance",
        var id when id.StartsWith("PET-", StringComparison.Ordinal) => "journal",
        "AUTH-02" or "UX-02" => "journal",
        _ => "directory"
    };
}
