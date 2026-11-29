using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SonaBar.Core;
using SonaBar.Storage;
using SonaBar.Updater;
using Xunit;

namespace SonaBar.Tests;

public sealed class ConnectorUpdateTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"SonaBar-connectors-"+Guid.NewGuid());
    private static readonly DateTimeOffset Now=DateTimeOffset.Parse("2026-11-29T08:00:00Z");
    private static string Calendar(string events)=>"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//SonaBar Tests//EN\r\n"+events+"END:VCALENDAR\r\n";
    private static string Event(string fields)=>"BEGIN:VEVENT\r\nUID:public-fixture\r\nSUMMARY:Design review\r\n"+fields+"\r\nEND:VEVENT\r\n";
    [Fact]public void CalendarRecurrencesExceptionsAndUtcTimesAreCorrect()
    {
        var rows=CalendarConnector.Parse(Calendar(Event("DTSTART:20261129T100000Z\r\nDTEND:20261129T110000Z\r\nRRULE:FREQ=DAILY;COUNT=3\r\nEXDATE:20261130T100000Z")),Now);
        Assert.Equal(2,rows.Length);Assert.Equal(DateTimeOffset.Parse("2026-11-29T10:00Z"),rows[0].Start);Assert.Equal(1,(rows[0].End-rows[0].Start).TotalHours);Assert.Equal(1,rows[1].Start.Day);Assert.NotEqual(rows[0].Id,rows[1].Id);
    }
    [Fact]public void CalendarPreservesNamedTimezoneAcrossDst()
    {
        var rows=CalendarConnector.Parse(Calendar(Event("DTSTART;TZID=Europe/Berlin:20270327T100000\r\nDTEND;TZID=Europe/Berlin:20270327T110000\r\nRRULE:FREQ=DAILY;COUNT=3")),DateTimeOffset.Parse("2027-03-26T08:00Z"));
        Assert.Equal(3,rows.Length);Assert.Equal(9,rows[0].Start.UtcDateTime.Hour);Assert.Equal(8,rows[1].Start.UtcDateTime.Hour);
    }
    [Fact]public void SimultaneousMeetingsAreNotCollapsedAndMovedInstancesReplaceOriginals()
    {
        var first=Event("DTSTART:20261129T100000Z\r\nDTEND:20261129T110000Z\r\nRRULE:FREQ=DAILY;COUNT=2");var other=Event("DTSTART:20261129T100000Z\r\nDTEND:20261129T110000Z").Replace("UID:public-fixture","UID:other");var moved=Event("RECURRENCE-ID:20261130T100000Z\r\nDTSTART:20261130T120000Z\r\nDTEND:20261130T130000Z");
        var rows=CalendarConnector.Parse(Calendar(first+other+moved),Now);Assert.Equal(3,rows.Length);Assert.Equal(2,rows.Count(x=>x.Start.Day==29));Assert.Equal(12,rows.Single(x=>x.Start.Day==30).Start.Hour);
    }
    [Fact]public void ExcessiveCalendarNestingIsRejectedBeforeParsing()=>Assert.Throws<InvalidDataException>(()=>CalendarConnector.Parse("BEGIN:VCALENDAR\n"+string.Concat(Enumerable.Repeat("BEGIN:VALARM\n",20)),Now));
    [Fact]public void AllDayFloatingAndCancellationRemainDistinct()
    {
        var day=CalendarConnector.Parse(Calendar(Event("DTSTART;VALUE=DATE:20261130\r\nDTEND;VALUE=DATE:20261201")),Now);Assert.True(Assert.Single(day).AllDay);Assert.Equal(TimeSpan.FromDays(1),day[0].End-day[0].Start);
        var floating=CalendarConnector.Parse(Calendar(Event("DTSTART:20261130T100000\r\nDTEND:20261130T110000")),Now);Assert.Equal(10,Assert.Single(floating).Start.LocalDateTime.Hour);
        Assert.Empty(CalendarConnector.Parse(Calendar(Event("DTSTART:20261130T100000Z\r\nSTATUS:CANCELLED")),Now));
    }
    [Theory][InlineData("FREQ=SECONDLY")][InlineData("FREQ=MINUTELY")][InlineData("FREQ=HOURLY")][InlineData("FREQ=DAILY;BYSECOND=1,2,3")]
    public void ExpensiveRecurrenceIsRejected(string rule)=>Assert.Throws<InvalidDataException>(()=>CalendarConnector.Parse(Calendar(Event("DTSTART:20261129T100000Z\r\nRRULE:"+rule)),Now));
    [Fact]public void InvalidAndOversizedCalendarsAreRejected()
    {
        Assert.Throws<InvalidDataException>(()=>CalendarConnector.Parse("not a calendar",Now));Assert.Throws<InvalidDataException>(()=>CalendarConnector.Parse(new string('x',2_000_001),Now));Assert.Throws<OperationCanceledException>(()=>CalendarConnector.Parse(Calendar(Event("DTSTART:20261129T100000Z")),Now,new CancellationToken(true)));
    }
    [Fact]public async Task CalendarConsentPersistenceManualSyncAndDeletionWorkOffline()
    {
        Directory.CreateDirectory(root);var source=Path.Combine(root,"selected.ics");var tomorrow=DateTime.UtcNow.Date.AddDays(1).ToString("yyyyMMdd");await File.WriteAllTextAsync(source,Calendar(Event($"DTSTART:{tomorrow}T100000Z\r\nDTEND:{tomorrow}T110000Z\r\nATTENDEE:mailto:private@example.invalid\r\nDESCRIPTION:PRIVATE_BODY")));
        var connector=new CalendarConnector(root);Assert.False(connector.Status.Connected);Assert.Empty(connector.Upcoming(DateTimeOffset.UtcNow));await connector.ConnectAsync(source,default);Assert.Single(connector.Upcoming(DateTimeOffset.UtcNow));Assert.False(connector.Connection!.Reminders);
        var cache=await File.ReadAllTextAsync(Path.Combine(root,"calendar-connector.json"));Assert.DoesNotContain("private@example",cache);Assert.DoesNotContain("PRIVATE_BODY",cache);Assert.Single(new CalendarConnector(root).Upcoming(DateTimeOffset.UtcNow));
        connector.SetPermissions(false,true);Assert.Empty(connector.Upcoming(DateTimeOffset.UtcNow));Assert.False(connector.Connection!.Reminders);await connector.SynchronizeAsync(default);Assert.False(connector.Connection!.Display);
        await File.WriteAllTextAsync(source,"bad input");await Assert.ThrowsAsync<InvalidDataException>(()=>connector.SynchronizeAsync(default));Assert.Single(connector.Connection!.Meetings);
        connector.Disconnect();Assert.False(connector.Status.Connected);Assert.Null(new CalendarConnector(root).Connection);Assert.True(File.Exists(source));
    }
    [Theory][InlineData("https://github.com/a/b")][InlineData("../secret")][InlineData("a/b/c")][InlineData("a/..")][InlineData("a/b?token=x")]
    public void GitHubOnlyAcceptsExactPublicRepositoryIdentifiers(string name)=>Assert.False(GitHubConnector.ValidRepository(name));
    [Fact]public async Task PublicRepositoryRequiresExplicitConnectAndDoesNotRetainUnrelatedApiData()
    {
        var calls=0;using var http=new HttpClient(new Handler(request=>{calls++;Assert.Equal("https://api.github.com/repos/silasnetwin/SonaBar",request.RequestUri!.AbsoluteUri);Assert.Null(request.Headers.Authorization);return Json(new{full_name="silasnetwin/SonaBar",@private=false,language="C#",default_branch="main",stargazers_count=12,description="UNRETAINED_BODY"});}));
        var connector=new GitHubConnector(root,http);Assert.Equal(0,calls);Assert.False(connector.Status.Connected);await connector.ConnectAsync("silasnetwin/SonaBar",default);Assert.Equal(12,connector.Repository!.Stars);Assert.DoesNotContain("UNRETAINED_BODY",File.ReadAllText(Path.Combine(root,"github-connector.json")));Assert.Equal("silasnetwin/SonaBar",new GitHubConnector(root,http).Repository!.FullName);connector.Disconnect();Assert.Null(new GitHubConnector(root,http).Repository);
    }
    [Theory][InlineData(HttpStatusCode.Unauthorized)][InlineData(HttpStatusCode.NotFound)][InlineData(HttpStatusCode.Forbidden)]
    public async Task AuthenticationOrPermissionFailureNeverConnects(HttpStatusCode status)
    {using var http=new HttpClient(new Handler(_=>new(status)));var connector=new GitHubConnector(root,http);await Assert.ThrowsAsync<InvalidDataException>(()=>connector.ConnectAsync("owner/repo",default));Assert.False(connector.Status.Connected);}
    [Fact]public async Task DisconnectDuringRepositoryRequestCannotRestoreAccess()
    {
        GitHubConnector? connector=null;using var http=new HttpClient(new Handler(_=>{connector!.Disconnect();return Json(new{full_name="owner/repo",@private=false,language="C#",default_branch="main",stargazers_count=0});}));connector=new(root,http);await Assert.ThrowsAsync<OperationCanceledException>(()=>connector.ConnectAsync("owner/repo",default));Assert.False(connector.Status.Connected);
    }
    private static object Release(bool prerelease=false,bool draft=false,string tag="v0.2.0",string url="https://github.com/silasnetwin/SonaBar/releases/download/v0.2.0/SonaBar-Setup.exe",string? hash=null)=>new{draft,prerelease,tag_name=tag,html_url="https://github.com/silasnetwin/SonaBar/releases/tag/"+tag,published_at="2026-11-28T10:00:00Z",body="Public release notes",assets=new[]{new{name="SonaBar-Setup.exe",browser_download_url=url,size=3,digest=hash is null?null:"sha256:"+hash}}};
    [Fact]public async Task ReleaseChannelsDraftsAndOfficialAssetOriginAreValidated()
    {
        using var http=new HttpClient(new Handler(_=>Json(new[]{Release(),Release(true,tag:"v0.3.0-dev"),Release(draft:true,tag:"v9.0.0")})));var service=new GitHubReleaseService(http);Assert.Equal("v0.2.0",(await service.CheckAsync("stable",new(0,1,3),default)).Latest!.Tag);Assert.Equal("v0.3.0-dev",(await service.CheckAsync("development",new(0,1,3),default)).Latest!.Tag);
        using var external=new HttpClient(new Handler(_=>Json(new[]{Release(url:"https://evil.invalid/package.exe")})));Assert.Empty((await new GitHubReleaseService(external).CheckAsync("stable",new(0,1,3),default)).Latest!.Packages);
    }
    [Fact]public async Task EmptyReleaseAndMissingDigestAreReportedHonestly()
    {
        using var empty=new HttpClient(new Handler(_=>Json(Array.Empty<object>())));var check=await new GitHubReleaseService(empty).CheckAsync("stable",new(0,1,3),default);Assert.Null(check.Latest);Assert.Contains("No valid",check.Message);
        using var http=new HttpClient(new Handler(_=>Json(new[]{Release()})));var release=(await new GitHubReleaseService(http).CheckAsync("stable",new(0,1,3),default)).Latest!;Assert.Null(release.Packages[0].Sha256);await Assert.ThrowsAsync<InvalidDataException>(()=>new GitHubReleaseService(http).DownloadAsync(release.Packages[0],root,null,default));Assert.False(Directory.Exists(root));
    }
    [Theory][InlineData("../SonaBar.exe")][InlineData("Other.exe")][InlineData("SonaBar.cmd")][InlineData("SonaBar..exe")]
    public void PackageNamesCannotEscapeDownloadDirectory(string name)=>Assert.False(GitHubReleaseService.SafeName(name));
    [Fact]public async Task DownloadsVerifySizeDigestPreserveExistingFilesAndNeverExecute()
    {
        var bytes=Encoding.UTF8.GetBytes("abc");var hash=Convert.ToHexString(SHA256.HashData(bytes));var package=new GitHubPackage("SonaBar-test.exe","https://github.com/silasnetwin/SonaBar/releases/download/v1/SonaBar-test.exe",3,hash);using var http=new HttpClient(new Handler(_=>new(HttpStatusCode.OK){Content=new ByteArrayContent(bytes)}));var service=new GitHubReleaseService(http);await service.DownloadAsync(package,root,null,default);Assert.Equal(bytes,File.ReadAllBytes(Path.Combine(root,package.Name)));
        await Assert.ThrowsAsync<InvalidDataException>(()=>service.DownloadAsync(package with{Sha256=new string('0',64)},root,null,default));Assert.Equal(bytes,File.ReadAllBytes(Path.Combine(root,package.Name)));Assert.Empty(Directory.GetFiles(root,"*.partial"));
        await Assert.ThrowsAsync<InvalidDataException>(()=>service.DownloadAsync(package with{Bytes=4},root,null,default));Assert.Contains("ZoneId=3",File.ReadAllText(Path.Combine(root,package.Name)+":Zone.Identifier"));
    }
    [Fact]public void NewFeaturesAreOfflineAndPrivateByDefault(){var settings=new AppSettings();Assert.False(settings.GithubUpdateChecks);Assert.False(settings.McpEnabled);Assert.Equal(13,McpPolicy.Diagnostics.Length+McpPolicy.Notes.Length);}
    private static HttpResponseMessage Json(object value)=>new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(value),Encoding.UTF8,"application/json")};
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> send):HttpMessageHandler{protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){token.ThrowIfCancellationRequested();var response=send(request);response.RequestMessage=request;return Task.FromResult(response);}}
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}
}
