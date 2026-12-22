using System;

namespace PatchMonitor
{
    /// <summary>
    /// One patch event, in the exact shape we write to the JSON file.
    ///
    /// This class is just a container: properties in, nothing else.
    /// The JSON writer turns these property names into camelCase, so
    /// TimestampUtc becomes "timestampUtc" in the file.
    /// </summary>
    public class PatchEvent
    {
        /// <summary>
        /// Version of this record shape. If we ever change the shape,
        /// we bump this number so the dashboard can tell old records
        /// from new ones instead of guessing.
        /// </summary>
        public int SchemaVersion { get; set; } = 1;

        /// <summary>Which server this came from. The machine name for now.</summary>
        public string ServerId { get; set; } = "";

        /// <summary>
        /// When the event happened, always in UTC. The dashboard converts
        /// to local time for display. Storing local time is how you get
        /// bitten by daylight saving and servers in other time zones.
        /// </summary>
        public DateTime TimestampUtc { get; set; }

        /// <summary>What kind of event this is. Always "patch" in v0.1.</summary>
        public string Category { get; set; } = "patch";

        /// <summary>Windows Event ID: 19 = installed, 20 = failed.</summary>
        public int EventId { get; set; }

        /// <summary>Who wrote the event, e.g. Microsoft-Windows-WindowsUpdateClient.</summary>
        public string Provider { get; set; } = "";

        /// <summary>Which log it came from, e.g. System.</summary>
        public string Channel { get; set; } = "";

        /// <summary>
        /// The KB number, e.g. "KB5034441", or null if the message did
        /// not contain one. Null is honest; we never invent a KB number.
        /// </summary>
        public string? Kb { get; set; }

        /// <summary>"installed", "failed", or "unknown".</summary>
        public string Result { get; set; } = "unknown";

        /// <summary>
        /// The event's record number inside its log. Together with the
        /// channel and server, this identifies the event uniquely, which
        /// is how we will avoid duplicates later.
        /// </summary>
        public long? RecordId { get; set; }

        /// <summary>
        /// The event message text, cleaned and length-capped by the parser.
        /// Kept so a human can see exactly what Windows said.
        /// </summary>
        public string Message { get; set; } = "";
    }
}
