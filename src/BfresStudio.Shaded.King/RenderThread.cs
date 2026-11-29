using BfresStudio.Rendering;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace BfresStudio.Shaded.King;

/// <summary>A background thread with a GL context of its own, running jobs one after another and keeping only the latest job posted under a key.</summary>
/// <remarks>
/// It is created on the window's thread. A picture request replaced by a newer one before it started is dropped, so a camera that keeps moving costs one picture at a time and never a queue of
/// old ones; jobs posted with no key all run. A job that throws is passed to the handler and the thread goes on.
/// </remarks>
internal sealed class RenderThread : IDisposable
{
    private readonly object _gate = new();
    private readonly List<(string? Key, Action Job)> _jobs = [];
    private readonly Thread _thread;
    private readonly IGLContext _context;
    private readonly Action<Exception> _failed;
    private bool _stopped, _running;
    private GL? _gl;

    public RenderThread(ISharedContexts contexts, string name, Action<Exception> failed)
    {
        _context = contexts.Create();
        _failed = failed;
        _thread = new Thread(Loop) { IsBackground = true, Name = name };
        _thread.Start();
    }

    // The context, current on this thread; for use by jobs only.
    public IGLContext Context => _context;

    public GL Gl => _gl ??= GL.GetApi(_context);

    public int Pending
    {
        get
        {
            lock (_gate) return _jobs.Count + (_running ? 1 : 0);
        }
    }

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

    // Posts a job and waits for it, for work that must be over before the caller goes on.
    public void Run(Action job, TimeSpan limit)
    {
        ManualResetEventSlim done = new();
        Post(() =>
        {
            try { job(); }
            finally { done.Set(); }
        });
        // The event is left to the collector when the wait gives up, since the job will still set it.
        if (done.Wait(limit)) done.Dispose();
    }

    private void Loop()
    {
        _context.MakeCurrent();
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
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // Anything left unhandled on this thread would end the application.
                Console.Error.WriteLine(e);
                _failed(e);
            }
            finally
            {
                lock (_gate) _running = false;
            }
        }
    }

    // A thread in the middle of a long job is left behind after a moment; it ends with the process.
    public void Dispose()
    {
        lock (_gate)
        {
            _stopped = true;
            _jobs.Clear();
            Monitor.PulseAll(_gate);
        }

        _thread.Join(1000);
    }
}
