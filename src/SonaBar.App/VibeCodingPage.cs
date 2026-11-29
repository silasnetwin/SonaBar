using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using System.Windows.Automation;
using Microsoft.Win32;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private UIElement VibeCodingPage()
    {
        var handoff=new WorkspaceHandoff(Brand.DataRoot);
        var status=Ui.Text("",13,true);var list=new ListBox{Height=180};AutomationProperties.SetName(list,"Approved workspace vocabulary");var search=Ui.Input("");AutomationProperties.SetName(search,"Search workspace vocabulary");
        var output=Ui.Text("Test a spoken phrase without recording, insertion or a writing model.",13,true);var input=Ui.Input("Main Window C S");AutomationProperties.SetName(input,"Coding correction test phrase");
        void Refresh()
        {
            var snapshot=c.Workspace.Snapshot;status.Text=snapshot is null?"No workspace connected. Coding corrections are inactive.":$"{snapshot.Root}\n{c.Workspace.Count:N0} terms · snapshot {snapshot.Updated.LocalDateTime:g}. Refresh explicitly after changes.";
            list.ItemsSource=c.Workspace.Terms.Where(x=>x.Text.Contains(search.Text,StringComparison.OrdinalIgnoreCase)).Take(200).Select(x=>$"{x.Text}  ·  {x.Kind}").ToArray();
        }
        search.TextChanged+=(_,_)=>Refresh();Refresh();
        var actions=Ui.Row(Ui.AsyncButton("Connect workspace…",async()=>
        {
            if(c.Busy){status.Text="Finish recording before changing workspace context.";return;}
            var picker=new OpenFolderDialog{Title="Approve one local Git workspace for SonaBar vocabulary",Multiselect=false};if(picker.ShowDialog(this)!=true)return;
            if(!Confirm("Index filenames and declared symbols in this selected Git repository? Secret/dependency/generated files and ignored paths are excluded. Only vocabulary is saved locally; no source code is uploaded."))return;
            await c.Workspace.RefreshAsync(picker.FolderName,CancellationToken.None);Refresh();
        }),Ui.AsyncButton("Refresh",async()=>{if(c.Busy){status.Text="Finish recording first.";return;}if(c.Workspace.Snapshot is not {} selected){status.Text="Connect a workspace first.";return;}await c.Workspace.RefreshAsync(selected.Root,CancellationToken.None);Refresh();}),Ui.Button("Disconnect & remove",()=>{if(c.Busy){status.Text="Finish recording first.";return;}handoff.Revoke();c.Workspace.Disconnect();Refresh();}));
        var apps=Ui.Input(c.Settings.VibeCodingApps);AutomationProperties.SetName(apps,"Vibe Coding application executables");apps.MaxLength=4096;apps.Height=64;apps.TextWrapping=TextWrapping.Wrap;apps.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;apps.LostKeyboardFocus+=(_,_)=>{c.Settings.VibeCodingApps=apps.Text;c.SaveDesktopPreferences();};
        var page=Ui.Stack(
            Ui.Card(Ui.Text("Coding dictation",20),Ui.Text("Optional, evidence-based corrections after speech recognition. Parakeet has no acoustic vocabulary boosting. Commands stay text; SonaBar never runs or submits them.",13,true),
                Ui.SettingRow("Enable Vibe Coding","Off by default.",Ui.Check("",c.Settings.VibeCodingEnabled,value=>{c.Settings.VibeCodingEnabled=value;c.SaveDesktopPreferences();})),
                Ui.SettingRow("Only in configured applications","Turn off only if you want coding corrections in every application.",Ui.Check("",c.Settings.VibeCodingAutomatic,value=>{c.Settings.VibeCodingAutomatic=value;c.SaveDesktopPreferences();})),
                Ui.Text("Application executables",13),Ui.Text("Semicolon-separated. Browser entries apply to the whole browser, not specifically GitHub.",12,true),apps),
            Ui.Card(Ui.Text("Approved workspace",16),status,actions,Ui.Text("One repository at a time. No idle scanning. Git exclusions apply; bounded incremental refresh reuses unchanged files. IDE handoffs are explicit snapshots, not a live connection.",12,true),Ui.Text("Search vocabulary",12,true),search,list),
            Ui.Card(Ui.Text("Correction preferences",16),Ui.SettingRow("Filenames & extensions",null,Ui.Check("",c.Settings.VibeCodingFiles,value=>{c.Settings.VibeCodingFiles=value;c.SaveDesktopPreferences();})),Ui.SettingRow("Actual symbols", "Preserves the existing camelCase, PascalCase, snake_case or kebab-case spelling. Ambiguous matches and ordinary prose stay unchanged.",Ui.Check("",c.Settings.VibeCodingSymbols,value=>{c.Settings.VibeCodingSymbols=value;c.SaveDesktopPreferences();})),Ui.Text("Personal dictionary entries take precedence. Use technical context such as ‘class Build Report’, or dictate an exact unambiguous identifier phrase on its own.",12,true)),
            Ui.Card(Ui.Text("Test post-recognition correction",16),input,Ui.Button("Preview correction",()=>output.Text=c.Workspace.PrepareCodingText(input.Text,c.Settings)),output),
            Ui.Card(Ui.Text("VS Code vocabulary handoff",16),Ui.Text("Optional extension uses documented symbol providers in your trusted active workspace. Pair, explicitly export in VS Code, then import the signed snapshot here. No server, network or continuous indexing.",13,true),Ui.Row(
                Ui.Button("Create VS Code pairing",()=>{if(c.Workspace.Snapshot is not {} selected){status.Text="Connect a workspace first.";return;}handoff.Pair(selected);var security=new System.Security.AccessControl.FileSecurity();security.SetAccessRuleProtection(true,false);security.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User!,System.Security.AccessControl.FileSystemRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));new FileInfo(handoff.PairingPath).SetAccessControl(security);output.Text="In VS Code: SonaBar: Connect workspace snapshot. Select "+handoff.PairingPath;}),
                Ui.AsyncButton("Import IDE snapshot…",async()=>{if(c.Busy){status.Text="Finish recording first.";return;}if(c.Workspace.Snapshot is not {} selected){status.Text="Connect a workspace first.";return;}var dialog=new OpenFileDialog{Filter="SonaBar snapshot|*.sonabar-vocabulary.json"};if(dialog.ShowDialog(this)!=true)return;if(new FileInfo(dialog.FileName).Length>1_000_000)throw new InvalidDataException("Snapshot too large.");var payload=handoff.Verify(await File.ReadAllTextAsync(dialog.FileName),DateTimeOffset.UtcNow,selected.Root);c.Workspace.ImportIde(payload);Refresh();output.Text="Approved IDE snapshot imported. Refresh explicitly when needed.";}),
                Ui.Button("Revoke IDE pairing",()=>{handoff.Revoke();output.Text="Pairing revoked. Already approved vocabulary stays until Disconnect & remove.";})),Ui.Text("Codex/Visual Studio/Cursor/Terminal use manual workspace context. GitHub in a browser has no direct integration. No file tagging or prompt submission is claimed.",12,true)));
        return page;
    }
}
