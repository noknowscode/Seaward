namespace UnoSurvey.Presentation;

/// <summary>Copy for the destinations that are planned but not designed yet.</summary>
public record ComingSoon(string Eyebrow, string Title, string Body, string Hint);

public partial record StationPlanModel
{
    public ComingSoon Info { get; } = new("STATION PLAN · 14 STATIONS", "Station plan",
        "Every station on the leg with its depth, gear and the window it needs. Next up after the day planner.",
        "Today's stations are on the plan of the day.");
}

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
