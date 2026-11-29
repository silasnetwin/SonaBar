using System.Diagnostics;
using System.Text.Json;
using System.Windows.Automation;
using SonaBar.Storage;
using SonaBar.WindowsIntegration;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private LocalDiagnosticsPipe? mcpHost;
    private string mcpStatus="Disabled";
    internal void StopMcpHost(){mcpHost?.Dispose();mcpHost=null;mcpStatus="Disabled";}
    internal void RefreshMcpHost()
    {
        StopMcpHost();if(!c.Settings.McpEnabled)return;
        try
        {
            var service=new ReadOnlyToolService(c.Notes,c.History,()=>c.Settings.McpEnabled,()=>c.Settings.McpPermissions??[],()=>
            {
                using var process=Process.GetCurrentProcess();process.Refresh();var model=c.Models.Catalog.FirstOrDefault(x=>x.Id==c.EffectiveSpeechModel);
                return new(c.Machine.State.ToString(),model is not null&&c.Models.IsInstalled(model),model?.Id??"Custom local model",c.Settings.Theme,c.Settings.Language,c.Settings.QuietMode,c.Settings.CpuThreads,c.Workspace.Snapshot is not null,c.Workspace.Count,c.Workspace.Snapshot?.Updated,c.Models.Catalog.Take(64).Select(m=>new PublicModel(m.Id,m.Engine,c.Models.IsInstalled(m),m.License)).ToArray(),process.WorkingSet64,process.TotalProcessorTime.TotalSeconds);
            });
            mcpHost=new(Brand.DataRoot,(request,token)=>Task.Run(()=>service.Handle(request),token));mcpStatus="Ready for a local client · no stdio server until requested";
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){mcpStatus="Unavailable: another desktop instance may own this endpoint";}
    }
    private string McpExecutable=>Path.Combine(AppContext.BaseDirectory,"SonaBar.Mcp.exe");
    private string McpConfiguration()=>"[mcp_servers.sonabar]\ncommand = "+JsonSerializer.Serialize(McpExecutable)+"\nargs = [\"--data-root\", "+JsonSerializer.Serialize(Brand.DataRoot)+"]\n";
    private UIElement McpSettings()
    {
        var status=Ui.Text(mcpStatus,13,true);var result=Ui.Text("No diagnostic test run yet.",13,true);
        var permissions=new StackPanel();
        foreach(var tool in McpPolicy.Diagnostics.Concat(McpPolicy.Notes))
        {
            var name=tool;permissions.Children.Add(Ui.Check(name,(c.Settings.McpPermissions??[]).Contains(name),value=>{c.Settings.McpPermissions=value?(c.Settings.McpPermissions??[]).Append(name).Distinct().ToList():(c.Settings.McpPermissions??[]).Where(x=>x!=name).ToList();c.SaveDesktopPreferences();}));
        }
        var config=Ui.Input(McpConfiguration(),true);config.IsReadOnly=true;config.Height=116;AutomationProperties.SetName(config,"Codex MCP configuration");
        return Ui.Stack(
            Ui.Card(Ui.Text("Local MCP",20),Ui.Text("Optional read-only access for coding clients. Diagnostics are sanitized. Approved notes may be sent to an external AI provider by your client; local transport does not keep that client offline.",13,true),Ui.SettingRow("Enable MCP","Off by default. The desktop endpoint runs only while enabled; a client starts stdio on demand.",Ui.Check("",c.Settings.McpEnabled,value=>{c.Settings.McpEnabled=value;c.SaveDesktopPreferences();RefreshMcpHost();status.Text=mcpStatus;})),status,
                Ui.AsyncButton("Test connection",async()=>{var watch=Stopwatch.StartNew();var response=await LocalDiagnosticsPipe.CallAsync(Brand.DataRoot,new("sonabar_get_status"),CancellationToken.None);result.Text=response.Success?$"Desktop read-only connection passed in {watch.ElapsedMilliseconds} ms. This is not a remote/client handshake.":response.Error; }),result),
            Ui.Card(Ui.Text("Tool permissions",16),Ui.Text("Note tools are off by default. Each note also needs its own explicit sharing approval. Editing a shared note revokes that approval.",13,true),permissions,Ui.Button("Revoke all access",()=>{c.Settings.McpEnabled=false;c.Settings.McpPermissions=[];c.Notes.RevokeAll();c.SaveDesktopPreferences();StopMcpHost();Navigate("MCP");})),
            Ui.Card(Ui.Text("Codex setup",16),Ui.Text("The desktop must be running with MCP enabled. Add this TOML block to your Codex MCP configuration, or use the documented codex mcp add command. Restart the client after changes. No client configuration is modified automatically.",13,true),config,Ui.Button("Copy configuration",()=>System.Windows.Clipboard.SetText(McpConfiguration())),Ui.Text(File.Exists(McpExecutable)?"Local stdio executable is installed.":"Publish the SonaBar.Mcp project beside the desktop executable before connecting.",12,true),Ui.Text("Client connection status is not inferred from a configured entry. Diagnostic tests verify reachability; clients launch/stop their own stdio process. If unavailable, open this development build, enable MCP, and check the exact executable/data-root configuration.",12,true)));
    }
}
