using System;
using System.Text;
using System.Text.RegularExpressions;

namespace PatchMonitor
{
    /// <summary>
    /// Turns a raw Windows event into a clean PatchEvent.
    ///
    /// SECURITY: the event message is treated as UNTRUSTED INPUT.
    /// Anyone who can write to an event log can put text in a message,
    /// and this code must never be tricked by that text. So we:
    ///   - cap the message length (no giant messages eating disk/memory)
    ///   - strip control characters, including newlines, so one event
    ///     can never forge extra lines in our JSON file (log injection)
    ///   - run the KB search with a timeout, so a crafted message
    ///     cannot make the pattern matcher spin forever (ReDoS)
    ///   - only accept a KB in the strict KB + 6-to-8-digits shape
    /// The message is data. It is never executed, never used as a file
    /// name, and never used as a command. Anywhere. Ever.
    /// </summary>
    public static class PatchEventParser
    {
        /// <summary>Longest message we will store. Real ones are far shorter.</summary>
        private const int MaxMessageLength = 4096;

        /// <summary>
        /// Finds KB numbers like KB5034441. The timeout is the security
        /// part: if matching ever takes longer than 100 milliseconds,
        /// it gives up instead of hanging the agent.
        /// </summary>
        private static readonly Regex KbPattern = new Regex(
            @"\bKB\d{6,8}\b",
            RegexOptions.IgnoreCase,
            TimeSpan.FromMilliseconds(100));

        public static PatchEvent Parse(
            int eventId,
            string provider,
            string channel,
            long? recordId,
            DateTime timestampUtc,
            string serverId,
            string? rawMessage)
        {
            string cleanMessage = CleanMessage(rawMessage);

            PatchEvent patchEvent = new PatchEvent();
            patchEvent.ServerId = serverId;
            patchEvent.TimestampUtc = timestampUtc;
            patchEvent.EventId = eventId;
            patchEvent.Provider = provider;
            patchEvent.Channel = channel;
            patchEvent.RecordId = recordId;
            patchEvent.Message = cleanMessage;
            patchEvent.Kb = FindKb(cleanMessage);
            patchEvent.Result = ResultForEventId(eventId);
            return patchEvent;
        }

        /// <summary>
        /// Event ID 19 means Windows Update installed something.
        /// Event ID 20 means an installation failed.
        /// Anything else is "unknown" — we do not guess.
        /// </summary>
        private static string ResultForEventId(int eventId)
        {
            if (eventId == 19)
            {
                return "installed";
            }
            if (eventId == 20)
            {
                return "failed";
            }
            return "unknown";
        }

        private static string? FindKb(string message)
        {
            try
            {
                Match match = KbPattern.Match(message);
                if (match.Success)
                {
                    return match.Value.ToUpperInvariant();
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // A hostile or pathological message. No KB is fine;
                // a hung agent is not.
                return null;
            }
            return null;
        }

        /// <summary>
        /// Caps length and replaces every control character (newline,
        /// tab, escape, and friends) with a plain space. This keeps
        /// one event on exactly one line of the JSON file and stops
        /// terminal escape tricks if someone views the file.
        /// </summary>
        private static string CleanMessage(string? rawMessage)
        {
            if (string.IsNullOrEmpty(rawMessage))
            {
                return "";
            }

            string capped = rawMessage;
            if (capped.Length > MaxMessageLength)
            {
                capped = capped.Substring(0, MaxMessageLength);
            }

            StringBuilder builder = new StringBuilder(capped.Length);
            foreach (char c in capped)
            {
                if (char.IsControl(c))
                {
                    builder.Append(' ');
                }
                else
                {
                    builder.Append(c);
                }
            }
            return builder.ToString().Trim();
        }
    }
}
