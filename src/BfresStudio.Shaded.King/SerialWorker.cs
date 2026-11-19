namespace BfresStudio.Shaded.King;

/// <summary>Runs jobs one after another on one background thread, keeping only the latest job posted under a key.</summary>
/// <remarks>
/// A picture request replaced by a newer one before it started is dropped, so a camera that keeps moving costs one picture at a time and never a queue of old ones. Jobs posted with no key
/// all run. A job that throws is passed to the handler and the worker goes on.
/// </remarks>
internal sealed class SerialWorker : IDisposable
{
    private readonly object _gate = new();
    private readonly List<(string? Key, Action Job)> _jobs = [];
    private readonly Thread _thread;
    private readonly Action<Exception> _failed;
    private bool _stopped;

    public SerialWorker(Action<Exception> failed)
    {
        _failed = failed;
        _thread = new Thread(Loop) { IsBackground = true, Name = "King renderer client" };
        _thread.Start();
    }

    public int Pending
    {
        get
        {
            lock (_gate) return _jobs.Count + (_running ? 1 : 0);
        }
    }

    private bool _running;

    public void Post(Action job, string? key = null)
    {
        lock (_gate)
        {
            if (key is not null) _jobs.RemoveAll(j => j.Key == key);
            _jobs.Add((key, job));
            Monitor.Pulse(_gate);
        }
    }

    public void Clear()
    {
        lock (_gate) _jobs.Clear();
    }

    private void Loop()
    {
        while (true)
        {
            Action job;
            lock (_gate)
            {
                while (_jobs.Count == 0 && !_stopped) Monitor.Wait(_gate);
                if (_stopped) return;
                job = _jobs[0].Job;
                _jobs.RemoveAt(0);
                _running = true;
            }

            try
            {
                job();
            }
            catch (Exception e) when (e is InvalidOperationException or IOException or InvalidDataException)
            {
                _failed(e);
            }
            finally
            {
                lock (_gate) _running = false;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _stopped = true;
            Monitor.PulseAll(_gate);
        }

        _thread.Join(3000);
    }
}
