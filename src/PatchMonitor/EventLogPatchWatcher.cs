using System;
using System.Diagnostics.Eventing.Reader;
using System.Runtime.Versioning;

namespace PatchMonitor
{
    /// <summary>
    /// Subscribes to patch events in the Windows System log.
    ///
    /// We ask Windows to notify us only about two Event IDs from one
    /// provider:
    ///   19 = update installed successfully
    ///   20 = update installation failed
    ///   Provider: Microsoft-Windows-WindowsUpdateClient
    ///
    /// That narrow subscription is deliberate. We do not read the whole
    /// System log and sort it out ourselves; Windows filters for us,
    /// which means less data, less CPU, and a smaller surface for
    /// hostile or malformed events to reach our code.
    ///
    /// This class only works on Windows. On anything else it refuses
    /// to start rather than failing in some confusing half-way state.
    /// </summary>
    // Tells the compiler (and any reader) this whole class is Windows-only,
    // so it can verify callers check the platform first.
    [SupportedOSPlatform("windows")]
    public class EventLogPatchWatcher : IDisposable
    {
        private readonly string _serverId;
        private readonly Action<PatchEvent> _onPatchEvent;
        private EventLogWatcher? _watcher;

        /// <param name="serverId">Name recorded on every event.</param>
        /// <param name="onPatchEvent">
        /// What to do with each patch event. Program.cs passes in a
        /// method that rate-limits and writes the event to disk.
        /// </param>
        public EventLogPatchWatcher(string serverId, Action<PatchEvent> onPatchEvent)
        {
            _serverId = serverId;
            _onPatchEvent = onPatchEvent;
        }

        public void Start()
        {
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException(
                    "The Event Log watcher only runs on Windows. " +
                    "Use --demo to see sample output on this machine.");
            }

            // XPath query: System log, Event ID 19 or 20, from the
            // Windows Update client provider only.
            string queryText =
                "*[System[(EventID=19 or EventID=20) and " +
                "Provider[@Name='Microsoft-Windows-WindowsUpdateClient']]]";

            EventLogQuery query = new EventLogQuery("System", PathType.LogName, queryText);

            _watcher = new EventLogWatcher(query);
            _watcher.EventRecordWritten += OnEventRecordWritten;
            _watcher.Enabled = true;
        }

        /// <summary>
        /// Called by Windows on a background thread each time a matching
        /// event is written. Everything here is wrapped so that one bad
        /// event can never crash the agent.
        /// </summary>
        private void OnEventRecordWritten(object? sender, EventRecordWrittenEventArgs args)
        {
            try
            {
                if (args.EventRecord == null)
                {
                    // Windows could not deliver the record. Nothing to
                    // parse; skipping beats crashing.
                    return;
                }

                using (EventRecord record = args.EventRecord)
                {
                    DateTime timestampUtc = record.TimeCreated.HasValue
                        ? record.TimeCreated.Value.ToUniversalTime()
                        : DateTime.UtcNow;

                    PatchEvent patchEvent = PatchEventParser.Parse(
                        eventId: record.Id,
                        provider: record.ProviderName ?? "",
                        channel: record.LogName ?? "System",
                        recordId: record.RecordId,
                        timestampUtc: timestampUtc,
                        serverId: _serverId,
                        rawMessage: SafeFormatMessage(record));

                    _onPatchEvent(patchEvent);
                }
            }
            catch (Exception ex)
            {
                // Log and keep watching. The exception message is the
                // only thing printed; no event content is echoed raw.
                Console.Error.WriteLine(
                    "PatchMonitor: skipped an event it could not process: " + ex.Message);
            }
        }

        /// <summary>
        /// Gets the human-readable message. This can fail if the
        /// provider's message resources are missing, so failure means
        /// an empty message, not a crash. The structured fields
        /// (Event ID, time, record ID) are still recorded.
        /// </summary>
        private static string SafeFormatMessage(EventRecord record)
        {
            try
            {
                return record.FormatDescription() ?? "";
            }
            catch
            {
                return "";
            }
        }

        public void Dispose()
        {
            if (_watcher != null)
            {
                _watcher.Enabled = false;
                _watcher.EventRecordWritten -= OnEventRecordWritten;
                _watcher.Dispose();
                _watcher = null;
            }
        }
    }
}
