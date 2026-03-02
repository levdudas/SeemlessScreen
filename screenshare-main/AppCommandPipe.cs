using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SeamlessSwitcher
{
    internal sealed class AppCommandPipe : IDisposable
    {
        private const string PipeName = "SeamlessSwitcher.CommandPipe";

        private readonly CancellationTokenSource _cancellation = new();
        private readonly Task _listenTask;

        public event Action<string>? CommandReceived;

        public AppCommandPipe()
        {
            _listenTask = Task.Run(ListenLoopAsync);
        }

        public static bool TrySend(string command, int timeoutMilliseconds = 250)
        {
            try
            {
                using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.Asynchronous);
                client.Connect(timeoutMilliseconds);

                using var writer = new StreamWriter(client, new UTF8Encoding(false), 1024, leaveOpen: false)
                {
                    AutoFlush = true
                };
                writer.WriteLine(command);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private async Task ListenLoopAsync()
        {
            while (!_cancellation.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(_cancellation.Token);
                    using var reader = new StreamReader(server, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, 1024, leaveOpen: false);
                    string? command = await reader.ReadLineAsync();
                    if (!string.IsNullOrWhiteSpace(command))
                    {
                        CommandReceived?.Invoke(command);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // Ignore and continue listening.
                }
            }
        }

        public void Dispose()
        {
            _cancellation.Cancel();
            try
            {
                _listenTask.Wait(300);
            }
            catch
            {
                // Ignore.
            }
            _cancellation.Dispose();
        }
    }
}
