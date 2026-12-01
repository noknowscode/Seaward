using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace UnoSurvey.Services;

/// <summary>
/// A value shared by several models (done marks, saved view). One writer API (Update);
/// every Watch() subscriber gets the current value, then each change. Models wrap Watch in Feed.AsyncEnumerable.
/// </summary>
public sealed class Signal<T>
{
    private readonly object _gate = new();
    private readonly List<ChannelWriter<T>> _subscribers = [];
    private T _value;

    public Signal(T initial) => _value = initial;

    public T Value
    {
        get
        {
            lock (_gate)
            {
                return _value;
            }
        }
    }

    public T Update(Func<T, T> change)
    {
        lock (_gate)
        {
            _value = change(_value);
            foreach (var s in _subscribers)
            {
                s.TryWrite(_value);
            }
            return _value;
        }
    }

    public async IAsyncEnumerable<T> Watch([EnumeratorCancellation] CancellationToken ct)
    {
        var channel = Channel.CreateUnbounded<T>(new UnboundedChannelOptions { SingleReader = true });
        T first;
        lock (_gate)
        {
            first = _value;
            _subscribers.Add(channel.Writer);
        }
        try
        {
            yield return first;
            while (await channel.Reader.WaitToReadAsync(ct).ConfigureAwait(false))
            {
                // Coalesce bursts: only the latest value matters to a view.
                var latest = default(T)!;
                var any = false;
                while (channel.Reader.TryRead(out var v))
                {
                    latest = v;
                    any = true;
                }
                if (any)
                {
                    yield return latest;
                }
            }
        }
        finally
        {
            lock (_gate)
            {
                _subscribers.Remove(channel.Writer);
            }
        }
    }
}
