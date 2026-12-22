using System;

namespace PatchMonitor
{
    /// <summary>
    /// A simple flood guard: at most N events per minute get written.
    ///
    /// A real server installs a handful of patches at a time. Hundreds
    /// of patch events in a minute means something is broken, looping,
    /// or hostile. Dropping the excess protects the disk and the CPU,
    /// and the caller prints a warning so the drop is never silent.
    /// </summary>
    public class EventRateLimiter
    {
        private readonly int _maxPerMinute;
        private readonly object _lock = new object();
        private DateTime _windowStartUtc = DateTime.UtcNow;
        private int _countInWindow = 0;

        public EventRateLimiter(int maxPerMinute)
        {
            _maxPerMinute = maxPerMinute;
        }

        /// <summary>Returns true if this event may be written.</summary>
        public bool Allow()
        {
            lock (_lock)
            {
                DateTime now = DateTime.UtcNow;
                if (now - _windowStartUtc >= TimeSpan.FromMinutes(1))
                {
                    _windowStartUtc = now;
                    _countInWindow = 0;
                }

                if (_countInWindow >= _maxPerMinute)
                {
                    return false;
                }

                _countInWindow++;
                return true;
            }
        }
    }
}
