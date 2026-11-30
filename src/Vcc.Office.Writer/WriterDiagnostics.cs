using System.Diagnostics;
using System.Text;

namespace Vcc.Office.Writer;

internal static class WriterDiagnostics
{
    private static readonly object Gate = new();
    internal static string LogPath { get; } = Path.Combine(AppContext.BaseDirectory, "logs",
        $"writer-proedit-{Environment.ProcessId}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.log");

    internal static bool Write(string message, Exception? exception = null)
    {
        var entry = $"[{DateTimeOffset.Now:O}] [thread {Environment.CurrentManagedThreadId}] {message}";
        if (exception is not null) entry += Environment.NewLine + exception;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                File.AppendAllText(LogPath, entry + Environment.NewLine, Encoding.UTF8);
            }
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Trace.TraceError("{0}{1}Unable to write {2}: {3}", entry, Environment.NewLine, LogPath, error);
            return false;
        }
    }
}
