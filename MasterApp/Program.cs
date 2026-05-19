using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;

class AgentResult
{
    public string AgentName { get; set; } = "";
    public string Message { get; set; } = "";
    public long TimeMs { get; set; }
}

class Program
{
    static async Task Main(string[] args)
    {
        int agentCount = 2;

        if (args.Length > 0)
        {
            int.TryParse(args[0], out agentCount);
            if (agentCount <= 0) agentCount = 2;
        }

        string pipeName = "NumberGuessPipe";
        int targetNumber = new Random().Next(1, 1001);

        Console.WriteLine("MASTER APPLICATION");
        Console.WriteLine("Random number X = " + targetNumber);
        Console.WriteLine("Starting agents...\n");

        string agentPath = FindAgentExePath();

        List<Task<AgentResult>> tasks = new List<Task<AgentResult>>();
        List<Process> processes = new List<Process>();

        for (int i = 1; i <= agentCount; i++)
        {
            string agentName = i == 1 ? "First" : i == 2 ? "Second" : i.ToString();

            tasks.Add(WaitForAgentAsync(pipeName, targetNumber, agentName));

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = agentPath,
                Arguments = $"{agentName} {pipeName}",
                UseShellExecute = false,
                CreateNoWindow = false
            };

            Process process = Process.Start(psi)!;
            processes.Add(process);

            TrySetCpuCore(process, i - 1);
        }

        Task<AgentResult> winnerTask = await Task.WhenAny(tasks);
        AgentResult winner = await winnerTask;

        Console.WriteLine("\n==============================");
        Console.WriteLine("Winner: Agent " + winner.AgentName);
        Console.WriteLine(winner.Message);
        Console.WriteLine("Winner time: " + winner.TimeMs + " ms");
        Console.WriteLine("==============================\n");

        AgentResult[] allResults = await Task.WhenAll(tasks);

        Console.WriteLine("All agent results:");
        foreach (AgentResult result in allResults)
        {
            Console.WriteLine($"{result.AgentName}: {result.TimeMs} ms | {result.Message}");
        }

        foreach (Process p in processes)
        {
            p.WaitForExit();
        }

        Console.WriteLine("\nPress any key to exit...");
        Console.ReadKey();
    }

    static async Task<AgentResult> WaitForAgentAsync(string pipeName, int number, string expectedAgentName)
    {
        Stopwatch stopwatch = new Stopwatch();

        using NamedPipeServerStream pipeServer =
            new NamedPipeServerStream(pipeName, PipeDirection.InOut, 10, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

        await pipeServer.WaitForConnectionAsync();

        stopwatch.Start();

        using StreamReader reader = new StreamReader(pipeServer);
        using StreamWriter writer = new StreamWriter(pipeServer) { AutoFlush = true };

        await writer.WriteLineAsync(number.ToString());

        string? message = await reader.ReadLineAsync();

        stopwatch.Stop();

        string agentName = ExtractAgentName(message ?? expectedAgentName);

        return new AgentResult
        {
            AgentName = agentName,
            Message = message ?? "No message received",
            TimeMs = stopwatch.ElapsedMilliseconds
        };
    }

    static string ExtractAgentName(string message)
    {
        string[] parts = message.Split(' ');

        if (parts.Length >= 2 && parts[0] == "Agent")
        {
            return parts[1];
        }

        return "Unknown";
    }

    static string FindAgentExePath()
    {
        DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);

        // From MasterApp/bin/Debug/net8.0 back to PipeAssignment folder
        for (int i = 0; i < 4; i++)
        {
            dir = dir.Parent!;
        }

        string agentExe = Path.Combine(dir.FullName, "AgentApp", "bin", "Debug", "net8.0", "AgentApp.exe");

        if (!File.Exists(agentExe))
        {
            Console.WriteLine("Agent executable not found:");
            Console.WriteLine(agentExe);
            Console.WriteLine("Build AgentApp first using: dotnet build AgentApp");
            Environment.Exit(1);
        }

        return agentExe;
    }

    static void TrySetCpuCore(Process process, int coreIndex)
    {
        try
        {
            int processorCount = Environment.ProcessorCount;
            int safeCore = coreIndex % processorCount;

            long mask = 1L << safeCore;
            process.ProcessorAffinity = (IntPtr)mask;

            Console.WriteLine($"Agent process {process.Id} assigned to CPU core {safeCore}");
        }
        catch
        {
            Console.WriteLine("CPU core assignment skipped. Administrator permission may be required.");
        }
    }
}