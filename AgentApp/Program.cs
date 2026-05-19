using System;
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        string agentName = args.Length > 0 ? args[0] : "Unknown";
        string pipeName = args.Length > 1 ? args[1] : "NumberGuessPipe";

        using NamedPipeClientStream pipeClient =
            new NamedPipeClientStream(".", pipeName, PipeDirection.InOut);

        await pipeClient.ConnectAsync();

        using StreamReader reader = new StreamReader(pipeClient);
        using StreamWriter writer = new StreamWriter(pipeClient) { AutoFlush = true };

        string? numberText = await reader.ReadLineAsync();

        if (numberText == null)
        {
            return;
        }

        int targetNumber = int.Parse(numberText);

        Random random = new Random(Guid.NewGuid().GetHashCode());
        int guess;
        int attempts = 0;

        do
        {
            guess = random.Next(1, 1001);
            attempts++;
        }
        while (guess != targetNumber);

        string message = $"Agent {agentName} guessed the number {targetNumber}. Attempts: {attempts}";
        await writer.WriteLineAsync(message);
    }
}