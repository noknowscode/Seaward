namespace UnoSurvey.Presentation;

/// <summary>Copy for the destinations that are planned but not designed yet.</summary>
public record ComingSoon(string Eyebrow, string Title, string Body, string Hint);

public partial record CastsDataModel
{
    public ComingSoon Info { get; } = new("CASTS AND DATA · 11 FILES", "Casts and data",
        "Profiles, property-vs-property plots and QC for every cast on the leg.",
        "The casts on SL-04 are listed on Along SL-04.");
}

public partial record CrewModel
{
    public ComingSoon Info { get; } = new("CREW · 9 ABOARD", "Crew",
        "Watches, roles and who is on deck for each job.",
        "The current watches are in the sidebar.");
}
