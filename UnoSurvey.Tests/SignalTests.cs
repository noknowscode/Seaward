namespace UnoSurvey.Tests;

public class SignalTests
{
    [Test]
    public async Task Watch_yields_the_current_value_then_changes()
    {
        var signal = new Signal<int>(1);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var seen = new List<int>();
        var reader = Task.Run(async () =>
        {
            await foreach (var v in signal.Watch(cts.Token))
            {
                seen.Add(v);
                if (v == 3)
                {
                    break;
                }
            }
        });
        await Task.Delay(100);
        signal.Update(v => v + 1);
        await Task.Delay(50);
        signal.Update(v => v + 1);
        await reader;

        seen.First().Should().Be(1);
        seen.Last().Should().Be(3);
        signal.Value.Should().Be(3);
    }
}
