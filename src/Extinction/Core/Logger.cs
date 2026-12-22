using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace Extinction.Core
{
    /// <summary>
    /// Centralized logger for the mod. Writes timestamped, level-prefixed
    /// entries to a log file and optionally to the attached console (SHVDN).
    /// All writes are thread-safe.
    /// </summary>
    public sealed class Logger : IDisposable
    {
        private readonly object _sync = new object();
        private StreamWriter _writer;
        private readonly Action<string> _consoleWriter;

        /// <summary>
        /// Initializes a new instance of the <see cref="Logger"/> class.
        /// </summary>
        /// <param name="logFilePath">Absolute or relative path of the log file.</param>
        /// <param name="consoleWriter">
        /// Optional sink for console output. When null, console logging is disabled.
        /// </param>
        /// <param name="logToFile">Whether file logging is enabled.</param>
        public Logger(string logFilePath, Action<string> consoleWriter = null, bool logToFile = true)
        {
            _consoleWriter = consoleWriter;
            LogToFile = logToFile;

            if (logToFile)
            {
                var dir = Path.GetDirectoryName(logFilePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                RotateIfOversized(logFilePath);
                // FileShare.ReadWrite permite múltiplos processos/escritores
                // simultâneos no mesmo arquivo (evita travamento em reload).
                _writer = new StreamWriter(
                    new FileStream(logFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite),
                    Encoding.UTF8) { AutoFlush = true };
            }
        }

        /// <summary>Maximum log size before rotation (5 MB, one backup kept).</summary>
        public const long MaxLogBytes = 5L * 1024L * 1024L;

        private static void RotateIfOversized(string logFilePath)
        {
            try
            {
                if (string.IsNullOrEmpty(logFilePath)) return;
                var info = new FileInfo(logFilePath);
                if (!info.Exists || info.Length <= MaxLogBytes) return;
                string backup = logFilePath + ".old";
                try { if (File.Exists(backup)) File.Delete(backup); } catch { }
                try { File.Move(logFilePath, backup); } catch { }
            }
            catch { }
        }

        /// <summary>
        /// Controls which levels are emitted. Messages below this level are skipped.
        /// </summary>
        public LogLevel MinLevel { get; set; } = LogLevel.Info;

        /// <summary>Whether file logging is enabled.</summary>
        public bool LogToFile { get; }

        /// <summary>Writes a trace-level message.</summary>
        public void Trace(string format, params object[] args) => Log(LogLevel.Trace, format, args);

        /// <summary>Writes a debug-level message.</summary>
        public void Debug(string format, params object[] args) => Log(LogLevel.Debug, format, args);

        /// <summary>Writes an info-level message.</summary>
        public void Info(string format, params object[] args) => Log(LogLevel.Info, format, args);

        /// <summary>Writes a warning-level message.</summary>
        public void Warning(string format, params object[] args) => Log(LogLevel.Warning, format, args);

        /// <summary>Writes an error-level message.</summary>
        public void Error(string format, params object[] args) => Log(LogLevel.Error, format, args);

        /// <summary>Writes an error-level message from an exception.</summary>
        public void Error(string context, Exception exception) =>
            Log(LogLevel.Error, $"{context}: {exception}");

        /// <summary>Writes a fatal-level message.</summary>
        public void Fatal(string format, params object[] args) => Log(LogLevel.Fatal, format, args);

        /// <summary>
        /// Emits a message at the given level, formatting with any arguments.
        /// </summary>
        public void Log(LogLevel level, string format, params object[] args)
        {
            if (level < MinLevel)
            {
                return;
            }

            var message = args?.Length > 0
                ? string.Format(CultureInfo.InvariantCulture, format, args)
                : format;

            var line = BuildLine(level, message);

            lock (_sync)
            {
                if (_writer != null)
                {
                    _writer.WriteLine(line);
                }

                _consoleWriter?.Invoke(line);
            }
        }

        private static string BuildLine(LogLevel level, string message)
        {
            var levelTag = level.ToString().ToUpperInvariant();
            return string.Format(
                CultureInfo.InvariantCulture,
                "[{0:HH:mm:ss}] [{1}] {2}",
                DateTime.Now,
                levelTag,
                message);
        }

        /// <summary>Destructor ensures resources are released.</summary>
        ~Logger() => Dispose(false);

        /// <inheritdoc />
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool disposing)
        {
            if (!disposing)
            {
                return;
            }

            lock (_sync)
            {
                if (_writer != null)
                {
                    _writer.Flush();
                    _writer.Dispose();
                    _writer = null;
                }
            }
        }
    }
}
