namespace UnoSurvey.Presentation;

/// <summary>Copy for the destinations that are planned but not designed yet.</summary>
public record ComingSoon(string Title, string Meta, string Body, string Hint);

public partial record CastsDataModel
{
    public ComingSoon Info { get; } = new("Casts and QC", "11 files on this leg",
        "Profiles, property-vs-property plots and QC for every cast on the leg.",
        "The casts on SL-04 and their QC status are on Line SL-04.");
}

public partial record CrewModel
{
    public ComingSoon Info { get; } = new("Crew and watches", "9 aboard",
        "Watches, roles and who is on deck for each job.",
        "Tonight's watches show in the rail while the Night plan is open.");
}
