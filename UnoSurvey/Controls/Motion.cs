namespace UnoSurvey.Controls;

/// <summary>
/// App-wide motion preference. When Reduced, entrance choreography and the compass sway jump to their end states.
/// Set from the in-app switch (sidebar settings).
/// </summary>
public static class Motion
{
    private static bool _reduced;

    public static event EventHandler? Changed;

    public static bool Reduced
    {
        get => _reduced;
        set
        {
            if (_reduced != value)
            {
                _reduced = value;
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }
    }
}
