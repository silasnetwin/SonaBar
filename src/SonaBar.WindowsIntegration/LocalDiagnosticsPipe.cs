using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SonaBar.Core;

namespace SonaBar.WindowsIntegration;

public sealed class LocalDiagnosticsPipe:IDisposable
{
    private readonly CancellationTokenSource lifetime=new();
    private NamedPipeServerStream? current;
    public Task Completion {get;}
    public static string Name(string root)=>"SilasNet.SonaBar.ReadOnly."+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(root).ToUpperInvariant())))[..24]+"."+System.Diagnostics.Process.GetCurrentProcess().SessionId;
    public LocalDiagnosticsPipe(string root,Func<LocalToolRequest,CancellationToken,Task<LocalToolResponse>> handler)
    {current=Create(Name(root));Completion=Loop(Name(root),handler);}
    private static NamedPipeServerStream Create(string name)=>new(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly|PipeOptions.FirstPipeInstance);
    public static async Task<string> ReadLineAsync(Stream stream,int limit,CancellationToken token)
    {
        var bytes=new byte[1024];using var buffer=new MemoryStream();
        while(true){var count=await stream.ReadAsync(bytes,token);if(count==0)throw new EndOfStreamException();var newline=Array.IndexOf(bytes,(byte)10,0,count);var used=newline>=0?newline:count;if(buffer.Length+used>limit)throw new InvalidDataException("Message exceeds the allowed size.");buffer.Write(bytes,0,used);if(newline>=0)return Encoding.UTF8.GetString(buffer.ToArray());}
    }
    private async Task Loop(string name,Func<LocalToolRequest,CancellationToken,Task<LocalToolResponse>> handler)
    {
        try
        {
            while(!lifetime.IsCancellationRequested)
            {
                using(var server=current!)
                {
                    await server.WaitForConnectionAsync(lifetime.Token);using var deadline=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);deadline.CancelAfter(TimeSpan.FromSeconds(8));
                    try
                    {
                        var json=await ReadLineAsync(server,32768,deadline.Token);var request=JsonSerializer.Deserialize<LocalToolRequest>(json)??throw new InvalidDataException();
                        var response=await handler(request,deadline.Token);var result=JsonSerializer.Serialize(response);if(Encoding.UTF8.GetByteCount(result)>196608)result=JsonSerializer.Serialize(new LocalToolResponse(false,Error:"response_too_large"));await server.WriteAsync(Encoding.UTF8.GetBytes(result+"\n"),deadline.Token);
                    }
                    catch(Exception error) when(error is IOException or JsonException or OperationCanceledException or ArgumentException){/* Malformed/closed callers never affect the app. */}
                }
                if(!lifetime.IsCancellationRequested)current=Create(name);
            }
        }
        catch(Exception error) when(error is OperationCanceledException or ObjectDisposedException or IOException){ }
    }
    public static async Task<LocalToolResponse> CallAsync(string root,LocalToolRequest request,CancellationToken token)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            using var client=new NamedPipeClientStream(".",Name(root),PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);await client.ConnectAsync(deadline.Token);await client.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request)+"\n"),deadline.Token);return JsonSerializer.Deserialize<LocalToolResponse>(await ReadLineAsync(client,196608,deadline.Token))??new(false,Error:"invalid_response");
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or OperationCanceledException or JsonException){if(token.IsCancellationRequested)throw;return new(false,Error:"desktop_unavailable_or_mcp_disabled");}
    }
    public void Dispose(){lifetime.Cancel();current?.Dispose();}
}
