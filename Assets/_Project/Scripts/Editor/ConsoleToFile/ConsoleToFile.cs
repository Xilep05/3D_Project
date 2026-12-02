using System;
using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

// temporary: copies the Console messages and the compiler errors to Temp/claude_preview/console.log
// (its own assembly, so it keeps working when the game scripts do not compile)
[InitializeOnLoad]
public static class ConsoleToFile
{
    private static readonly string LogPath = Path.Combine("Temp", "claude_preview", "console.log");
    private static readonly object Gate = new object();

    static ConsoleToFile()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
        Application.logMessageReceivedThreaded -= OnLog;
        Application.logMessageReceivedThreaded += OnLog;
        CompilationPipeline.assemblyCompilationFinished -= OnCompiled;
        CompilationPipeline.assemblyCompilationFinished += OnCompiled;
        Write("---- domain reload " + DateTime.Now.ToString("HH:mm:ss"));
    }

    private static void OnLog(string message, string stackTrace, LogType type)
    {
        string text = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + type + ": " + message;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            string[] lines = (stackTrace ?? "").Split('\n');
            text += "\n    " + string.Join("\n    ", lines, 0, Math.Min(lines.Length, 6));
        }
        Write(text);
    }

    private static void OnCompiled(string assembly, CompilerMessage[] messages)
    {
        foreach (CompilerMessage m in messages)
        {
            if (m.type == CompilerMessageType.Error) Write("[compile] " + Path.GetFileName(assembly) + ": " + m.message);
        }
    }

    private static void Write(string text)
    {
        lock (Gate)
        {
            try { File.AppendAllText(LogPath, text + Environment.NewLine); } catch { }
        }
    }
}
