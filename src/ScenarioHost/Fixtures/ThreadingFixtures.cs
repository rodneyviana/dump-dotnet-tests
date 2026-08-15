namespace ScenarioHost.Fixtures;

/// <summary>Starts background threads left in a variety of distinct wait/run states for !wthreads/!wclrstack/!wk/!wstack.</summary>
public sealed class ThreadingFixtures : IDisposable
{
    private readonly object _monitorLock = new();
    private readonly ManualResetEventSlim _waitHandle = new(initialState: false);
    private readonly Timer _timer;
    private readonly Thread _monitorBlockedThread;
    private readonly Thread _eventWaitingThread;
    private readonly Thread _cpuSpinThread;
    private volatile bool _stopping;
    private long _timerTickCount;
    private long _cpuSpinIterations;

    public long TimerTickCount => Interlocked.Read(ref _timerTickCount);
    public long CpuSpinIterations => Interlocked.Read(ref _cpuSpinIterations);

    public ThreadingFixtures()
    {
        // Holds _monitorLock forever so a second thread below can block on it.
        var lockHolderReady = new ManualResetEventSlim(false);
        var lockHolderThread = new Thread(() =>
        {
            lock (_monitorLock)
            {
                lockHolderReady.Set();
                while (!_stopping)
                {
                    Thread.Sleep(250);
                }
            }
        })
        { IsBackground = true, Name = "ScenarioHost.MonitorLockHolder" };
        lockHolderThread.Start();
        lockHolderReady.Wait();

        _monitorBlockedThread = new Thread(() =>
        {
            lock (_monitorLock)
            {
                // Never reached while the lock holder thread is alive; this thread stays blocked for !wthreads.
            }
        })
        { IsBackground = true, Name = "ScenarioHost.MonitorBlocked" };
        _monitorBlockedThread.Start();

        _eventWaitingThread = new Thread(() => _waitHandle.Wait())
        { IsBackground = true, Name = "ScenarioHost.EventWaiting" };
        _eventWaitingThread.Start();

        _cpuSpinThread = new Thread(() =>
        {
            while (!_stopping)
            {
                Interlocked.Increment(ref _cpuSpinIterations);
            }
        })
        { IsBackground = true, Name = "ScenarioHost.CpuSpin" };
        _cpuSpinThread.Start();

        _timer = new Timer(_ => Interlocked.Increment(ref _timerTickCount), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    public void Dispose()
    {
        _stopping = true;
        _waitHandle.Set();
        _timer.Dispose();
    }
}
