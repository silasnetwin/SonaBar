using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SonaBar.Core;
using Xunit;

namespace SonaBar.Tests;

public sealed class WorkspaceCodingTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"SonaBar-coding-"+Guid.NewGuid());
    private readonly string data=Path.Combine(Path.GetTempPath(),"SonaBar-coding-data-"+Guid.NewGuid());
    public WorkspaceCodingTests(){Directory.CreateDirectory(root);Directory.CreateDirectory(data);Git("init");File.WriteAllText(Path.Combine(root,".gitignore"),"ignored/\n*.ignored.cs\n");File.WriteAllText(Path.Combine(root,"MainWindow.cs"),"public class BuildReport { public void AppController() {} }");File.WriteAllText(Path.Combine(root,"AppController.cs"),"public class ProjectEngine {}");}
    private void Git(params string[] args){var start=new ProcessStartInfo("git"){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var arg in args)start.ArgumentList.Add(arg);using var p=Process.Start(start)!;p.WaitForExit();Assert.Equal(0,p.ExitCode);}
    private async Task<WorkspaceVocabulary> Index(){var index=new WorkspaceVocabulary(data);await index.RefreshAsync(root,CancellationToken.None);return index;}
    [Theory][InlineData(".env")][InlineData("nested/.env.local")][InlineData("node_modules/Private.cs")][InlineData("bin/Thing.cs")][InlineData("obj/Thing.cs")][InlineData("secrets/config.json")][InlineData("credentials.json")][InlineData("private-key.pem")][InlineData("../outside.cs")][InlineData("artifacts/test.cs")][InlineData(".git/config")]
    public void SensitiveAndUnrelatedPathsAreExcluded(string relative)=>Assert.False(WorkspaceVocabulary.Allowed(relative));
    [Fact] public async Task GitIgnoreIncludingTrackedFilesAndGeneratedSourcesAreNeverIndexed()
    {
        Directory.CreateDirectory(Path.Combine(root,"ignored"));File.WriteAllText(Path.Combine(root,"ignored","Hidden.cs"),"class PrivateHidden {}");Git("add","-f","ignored/Hidden.cs");
        File.WriteAllText(Path.Combine(root,"Foo.g.cs"),"class GeneratedName {}");File.WriteAllText(Path.Combine(root,"secret.cs"),"class PrivateSecret {}");
        var index=await Index();Assert.DoesNotContain(index.Terms,x=>x.Text.Contains("Hidden")||x.Text.Contains("Generated")||x.Text.Contains("Secret"));Assert.Contains(index.Terms,x=>x.Text=="BuildReport");
    }
    [Theory][InlineData("Main Window C S","MainWindow.cs")][InlineData("Build Report","BuildReport")][InlineData("class Build Report","class BuildReport")][InlineData("Klasse Build Report","Klasse BuildReport")][InlineData("file App Controller C S","file AppController.cs")][InlineData("Bitte Klasse Build Report verwenden","Bitte Klasse BuildReport verwenden")][InlineData("Please build report tomorrow","Please build report tomorrow")][InlineData("Ich möchte einen Build Report lesen","Ich möchte einen Build Report lesen")][InlineData("git status","git status")][InlineData("1011 Uhr","1011 Uhr")][InlineData("Ja ja ja","Ja ja ja")][InlineData("Datei Main Window C S, nein, App Controller C S","Datei AppController.cs")][InlineData("file Main Window C S, actually App Controller C S","file AppController.cs")][InlineData("Datei Main Window C S oder App Controller C S","Datei Main Window C S oder App Controller C S")]
    public async Task EvidenceAndExplicitContextAreRequired(string input,string expected){var index=await Index();Assert.Equal(expected,index.Correct(input,[]));}
    [Fact] public async Task PersonalVocabularyAmbiguityAndPreferencesTakePrecedence()
    {
        File.WriteAllText(Path.Combine(root,"Ambiguous.cs"),"class build_report {}");var index=await Index();Assert.Equal("Build Report",index.Correct("Build Report",[]));Assert.Equal("Main Window C S",index.Correct("Main Window C S",[],false));Assert.Equal("App Controller",index.Correct("App Controller",["App Controller"]));
    }
    [Fact] public async Task RefreshIsIncrementalRemovesDeletedTermsAndDisconnectPersists()
    {
        var index=await Index();var before=index.Snapshot!.Sources["MainWindow.cs"];await index.RefreshAsync(root,CancellationToken.None);Assert.Equal(0,index.LastSourceBytesRead);Assert.True(index.LastReusedFiles>=2);Assert.Equal(before.Stamp,index.Snapshot!.Sources["MainWindow.cs"].Stamp);
        File.Delete(Path.Combine(root,"MainWindow.cs"));await index.RefreshAsync(root,CancellationToken.None);Assert.DoesNotContain(index.Terms,x=>x.Text=="BuildReport");Assert.NotNull(new WorkspaceVocabulary(data).Snapshot);index.Disconnect();Assert.Null(new WorkspaceVocabulary(data).Snapshot);Assert.Equal("Build Report",index.Correct("Build Report",[]));
    }
    [Fact] public async Task SignedIdeSnapshotRequiresPairingExactRootFreshnessAndApprovedFiles()
    {
        var index=await Index();var bridge=new WorkspaceHandoff(data);bridge.Pair(index.Snapshot!);var pair=JsonSerializer.Deserialize<WorkspacePair>(File.ReadAllText(bridge.PairingPath),WorkspaceHandoff.Json)!;
        string Sign(IdeVocabulary p){var payload=JsonSerializer.Serialize(p,WorkspaceHandoff.Json);return JsonSerializer.Serialize(new SignedVocabulary(payload,Convert.ToHexString(HMACSHA256.HashData(Convert.FromHexString(pair.Key),Encoding.UTF8.GetBytes(payload)))),WorkspaceHandoff.Json);}
        var now=DateTimeOffset.UtcNow;var packet=new IdeVocabulary(root,now.ToUnixTimeSeconds(),[new("MainWindow.cs",[new("ApprovedSymbol","Symbol")])]);var signed=Sign(packet);index.ImportIde(bridge.Verify(signed,now,root));Assert.Contains(index.Terms,x=>x.Text=="ApprovedSymbol");
        Assert.Throws<InvalidDataException>(()=>bridge.Verify(signed.Replace("ApprovedSymbol","InjectedSymbol"),now,root));Assert.Throws<InvalidDataException>(()=>bridge.Verify(signed,now.AddHours(2),root));Assert.Throws<InvalidDataException>(()=>bridge.Verify(signed,now,root+"other"));
        Assert.Throws<InvalidDataException>(()=>bridge.Verify(Sign(packet with{Sources=[new(".env",[new("Password","Symbol")])]}),now,root));bridge.Revoke();Assert.Throws<InvalidDataException>(()=>bridge.Verify(signed,now,root));
    }
    [Fact] public void DisabledAndAppScopedModeNeverBroadensBrowserContext()
    {var settings=new AppSettings();Assert.False(settings.VibeActive("Code.exe"));settings.VibeCodingEnabled=true;Assert.True(settings.VibeActive("Code.exe"));Assert.True(settings.VibeActive("Codex.exe"));Assert.False(settings.VibeActive("chrome.exe"));Assert.False(settings.VibeActive("notepad.exe"));settings.VibeCodingAutomatic=false;Assert.True(settings.VibeActive("notepad.exe"));}
    [Theory][InlineData("WindowsTerminal.exe")][InlineData("Code.exe")][InlineData("devenv.exe")][InlineData("Cursor.exe")]
    public void CodingDeliveryCannotSubmitOrExecuteMultilineCommands(string app)
    {
        var settings=new AppSettings{VibeCodingEnabled=true,VibeCodingAutomatic=false};Assert.False(CodingDeliveryPolicy.For(settings,app,"git status").PressEnter);Assert.Throws<InvalidDataException>(()=>CodingDeliveryPolicy.For(settings,app,"git status\nnext command"));Assert.Throws<InvalidDataException>(()=>CodingDeliveryPolicy.For(settings,app,"git\tstatus"));
    }
    [Fact] public async Task LiteralSecretsAndCommentsCannotBecomeSymbols()
    {File.WriteAllText(Path.Combine(root,"Literal.cs"),"// class CommentOnly {}\npublic class ActualName { string value=\"class StringOnly {}\"; }");var index=await Index();Assert.Contains(index.Terms,x=>x.Text=="ActualName");Assert.DoesNotContain(index.Terms,x=>x.Text is "CommentOnly" or "StringOnly");}
    [Fact] public async Task PackageVocabularyReadsNamesWithoutRunningScriptsOrRetainingValues()
    {File.WriteAllText(Path.Combine(root,"package.json"),"{\"dependencies\":{\"SomeFramework\":\"1.0\"},\"scripts\":{\"postinstall\":\"class NeverExecute\"}}");var index=await Index();Assert.Contains(index.Terms,x=>x.Text=="SomeFramework"&&x.Kind=="Package");Assert.DoesNotContain(index.Terms,x=>x.Text=="NeverExecute");}
    [Fact] public void MalformedCachedSnapshotDoesNotBreakStartup()
    {File.WriteAllText(Path.Combine(data,"coding-workspace.json"),"{\"Root\":null,\"Sources\":null}");Assert.Null(new WorkspaceVocabulary(data).Snapshot);}
    [Fact] public async Task LargeSourceKeepsFilenameWithoutReadingItsContent()
    {File.WriteAllText(Path.Combine(root,"LargeController.cs"),"class NotReadFromLargeFile {}"+new string(' ',70000));var index=await Index();Assert.Contains(index.Terms,x=>x.Text=="LargeController.cs");Assert.DoesNotContain(index.Terms,x=>x.Text=="NotReadFromLargeFile");}
    [Fact] public async Task PersonalReplacementsAndPreferredCasingWinWithoutMutatingVocabulary()
    {
        var index=await Index();var settings=new AppSettings{CustomWords=["Codex"],VocabularyCorrections=[new("build report","PersonalReport")]};
        Assert.Equal("Codex",index.PrepareCodingText("codex",settings));Assert.Equal("class PersonalReport",index.PrepareCodingText("class build report",settings));Assert.Equal(new[]{"Codex"},settings.CustomWords);Assert.Equal("PersonalReport",Assert.Single(settings.VocabularyCorrections).Intended);
    }
    public void Dispose(){if(Directory.Exists(root)){foreach(var file in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories))File.SetAttributes(file,FileAttributes.Normal);Directory.Delete(root,true);}if(Directory.Exists(data))Directory.Delete(data,true);}
}
