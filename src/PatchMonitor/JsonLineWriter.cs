using System;
using System.IO;
using System.Text.Json;

namespace PatchMonitor
{
    /// <summary>
    /// Appends PatchEvents to a daily JSON Lines file:
    /// one event per line, e.g. events-2026-12-22.jsonl
    ///
    /// Why lines instead of one big JSON document? Appending a line is
    /// safe even if the machine loses power mid-write — at worst the
    /// last line is incomplete. Rewriting one growing JSON document
    /// risks corrupting the whole file.
    ///
    /// SECURITY:
    ///   - The file name is built ONLY from the date. Event data never
    ///     touches a file path, so a crafted message cannot steer
    ///     writes outside the output folder (path traversal).
    ///   - JSON is produced by the real serializer, never by gluing
    ///     strings together, so quotes or escapes in a message cannot
    ///     break out of their field (JSON injection).
    ///   - Files rotate at a size cap so a flood of events cannot
    ///     fill the disk.
    /// </summary>
    public class JsonLineWriter
    {
        /// <summary>Rotate the daily file once it passes this size (10 MB).</summary>
        private const long MaxFileBytes = 10 * 1024 * 1024;

        private readonly string _outputDirectory;
        private readonly object _writeLock = new object();
        private readonly JsonSerializerOptions _jsonOptions;

        public JsonLineWriter(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new ArgumentException(
                    "Output directory must not be empty.", nameof(outputDirectory));
            }

            _outputDirectory = outputDirectory;
            Directory.CreateDirectory(_outputDirectory);

            _jsonOptions = new JsonSerializerOptions();
            _jsonOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            _jsonOptions.WriteIndented = false; // one line per event
        }

        /// <summary>Writes one event and returns the file it went into.</summary>
        public string Write(PatchEvent patchEvent)
        {
            string json = JsonSerializer.Serialize(patchEvent, _jsonOptions);

            // Events can arrive on a background thread while the main
            // thread is doing something else. The lock makes sure two
            // writes never interleave into one garbled line.
            lock (_writeLock)
            {
                string path = PathForDate(patchEvent.TimestampUtc);
                RotateIfTooBig(path);
                File.AppendAllText(path, json + "\n");
                return path;
            }
        }

        private string PathForDate(DateTime timestampUtc)
        {
            string fileName = "events-" + timestampUtc.ToString("yyyy-MM-dd") + ".jsonl";
            return Path.Combine(_outputDirectory, fileName);
        }

        /// <summary>
        /// If today's file is already huge, move it aside with a time
        /// stamp and start fresh. Patch events are normally a handful
        /// a day; a 10 MB file means something is wrong or hostile,
        /// and either way the disk must not fill up.
        /// </summary>
        private void RotateIfTooBig(string path)
        {
            FileInfo info = new FileInfo(path);
            if (info.Exists && info.Length > MaxFileBytes)
            {
                string stamp = DateTime.UtcNow.ToString("HHmmss");
                string rotated = path + "." + stamp + ".old";
                File.Move(path, rotated);
            }
        }
    }
}
