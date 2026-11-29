using System.Text;
using System.Text.Json;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using SonaBar.Core;

namespace SonaBar.Storage;

/// <summary>One explicitly selected local ICS file. No watcher, URL fetch or automatic recording.</summary>
public sealed class CalendarConnector:IOptionalConnector
{
    private readonly string file;
    private readonly object gate=new();
    private long revision;
    private CalendarConnection? connection;
    public CalendarConnector(string root){Directory.CreateDirectory(root);file=Path.Combine(root,"calendar-connector.json");try{if(File.Exists(file)&&new FileInfo(file).Length<2_000_000){var saved=JsonSerializer.Deserialize<CalendarConnection>(File.ReadAllText(file));if(saved is not null&&saved.Meetings is {Length:<=1000}&&Path.IsPathFullyQualified(saved.Source)&&!new Uri(saved.Source).IsUnc&&saved.Meetings.All(x=>x is not null&&x.Title is {Length:<=160}&&x.End>=x.Start))connection=saved;}}catch(Exception error)when(error is IOException or JsonException or ArgumentException or UnauthorizedAccessException){}}
    public CalendarConnection? Connection{get{lock(gate)return connection;}}
    public ConnectorStatus Status {get{var c=Connection;return new("local-ics",c is not null,"Read only the selected ICS file; optionally display meeting titles/times and reminders",c?.Synced,c is null?"Disconnected":$"{c.Meetings.Length} occurrences · cached through {c.Through.ToLocalTime():d}");}}
    public IReadOnlyList<CalendarMeeting> Upcoming(DateTimeOffset now,int count=3){var c=Connection;return c is null||!c.Display?[]:c.Meetings.Where(x=>x.End>now).OrderBy(x=>x.Start).Take(Math.Clamp(count,0,100)).ToArray();}
    public async Task ConnectAsync(string source,CancellationToken token)
    {
        var path=Path.GetFullPath(source);if(new Uri(path).IsUnc)throw new InvalidDataException("Choose a local ICS file, not a network path.");
        long expected;lock(gate)expected=revision;
        var parsed=await ReadAsync(path,token);
        lock(gate){token.ThrowIfCancellationRequested();if(revision!=expected)throw new OperationCanceledException("Connector permission changed.");Store(parsed);revision++;}
    }
    public async Task SynchronizeAsync(CancellationToken token)
    {
        CalendarConnection prior;long expected;lock(gate){prior=connection??throw new InvalidOperationException("Import a local calendar first.");expected=revision;}
        var parsed=await ReadAsync(prior.Source,token);
        lock(gate){token.ThrowIfCancellationRequested();if(expected!=revision)throw new OperationCanceledException("Connector permission changed.");Store(parsed with{Display=prior.Display,Reminders=prior.Reminders});revision++;}
    }
    private static async Task<CalendarConnection> ReadAsync(string path,CancellationToken token)
    {
        if(!Path.IsPathFullyQualified(path)||new Uri(path).IsUnc)throw new InvalidDataException("Only the selected local calendar file can be read.");
        await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,4096,true);if(stream.Length>2_000_000)throw new InvalidDataException("ICS files are limited to 2 MB.");using var reader=new StreamReader(stream,Encoding.UTF8,true);var text=await reader.ReadToEndAsync(token);var now=DateTimeOffset.UtcNow;
        var meetings=await Task.Run(()=>Parse(text,now,token),token);return new(path,true,false,now,now.AddDays(90),meetings);
    }
    public void SetPermissions(bool display,bool reminders){lock(gate){if(connection is null)return;Store(connection with{Display=display,Reminders=display&&reminders});revision++;}}
    public void Disconnect(){lock(gate){if(File.Exists(file))File.Delete(file);connection=null;revision++;}}
    private void Store(CalendarConnection value){var temporary=file+".tmp";try{File.WriteAllText(temporary,JsonSerializer.Serialize(value));File.Move(temporary,file,true);connection=value;}finally{if(File.Exists(temporary))File.Delete(temporary);}}
    public static CalendarMeeting[] Parse(string text,DateTimeOffset now,CancellationToken token=default)
    {
        if(text.Length>2_000_000||!text.Contains("BEGIN:VCALENDAR",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Choose a valid ICS calendar up to 2 MB.");
        // Bound work before deserialization; sub-day recurring meetings are deliberately unsupported.
        var lines=text.Replace("\r\n ","").Replace("\r\n\t","").Split('\n');if(lines.Length>30000||lines.Any(x=>x.Length>10000)||lines.Count(x=>x.Trim().Equals("BEGIN:VEVENT",StringComparison.OrdinalIgnoreCase))>500||lines.Any(x=>x.StartsWith("RRULE",StringComparison.OrdinalIgnoreCase)&&System.Text.RegularExpressions.Regex.IsMatch(x,@"FREQ=(SECONDLY|MINUTELY|HOURLY)|BYSECOND=|BYMINUTE=|BYHOUR=",System.Text.RegularExpressions.RegexOptions.IgnoreCase)))throw new InvalidDataException("Calendar exceeds safe event or recurrence limits. Export daily or less frequent meetings.");
        var depth=0;foreach(var raw in lines){var line=raw.Trim();if(line.StartsWith("BEGIN:",StringComparison.OrdinalIgnoreCase)&&++depth>8)throw new InvalidDataException("Calendar nesting exceeds the safe limit.");if(line.StartsWith("END:",StringComparison.OrdinalIgnoreCase)&&--depth<0)throw new InvalidDataException("Invalid calendar structure.");}if(depth!=0)throw new InvalidDataException("Calendar structure is incomplete.");
        try
        {
            token.ThrowIfCancellationRequested();var calendar=Calendar.Load(text)??throw new InvalidDataException("No calendar found.");if(calendar.Events.Count>500)throw new InvalidDataException("Import up to 500 event definitions.");
            DateTimeOffset Instant(CalDateTime time)=>time.IsFloating||!time.HasTime?new DateTimeOffset(DateTime.SpecifyKind(time.Value,DateTimeKind.Local)):new DateTimeOffset(time.AsUtc);
            var rows=new List<CalendarMeeting>();var deadline=System.Diagnostics.Stopwatch.StartNew();
            foreach(var occurrence in calendar.GetOccurrences<CalendarEvent>(new CalDateTime(now.AddDays(-7).UtcDateTime),new EvaluationOptions{MaxUnmatchedIncrementsLimit=1000}))
            {
                token.ThrowIfCancellationRequested();if(deadline.Elapsed>TimeSpan.FromSeconds(3))throw new InvalidDataException("Calendar recurrence evaluation exceeded its work budget.");
                var start=Instant(occurrence.Period.StartTime);if(start>now.AddDays(90))break;if(rows.Count>=1000)throw new InvalidDataException("Calendar exceeds 1,000 occurrences in 90 days.");var e=(CalendarEvent)occurrence.Source;if(string.Equals(e.Status,"CANCELLED",StringComparison.OrdinalIgnoreCase))continue;
                var end=occurrence.Period.EffectiveEndTime is {} finish?Instant(finish):start.Add(occurrence.Period.StartTime.HasTime?TimeSpan.Zero:TimeSpan.FromDays(1));if(end<=now)continue;
                static string Title(string? value)=>string.IsNullOrWhiteSpace(value)?"Untitled meeting":new string(value.Where(c=>!char.IsControl(c)).Take(160).ToArray());
                rows.Add(new(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(e.Uid+"|"+start.ToString("O"))))[..24],Title(e.Summary),start,end,!occurrence.Period.StartTime.HasTime));
            }
            return rows.DistinctBy(x=>x.Id).OrderBy(x=>x.Start).ToArray();
        }
        catch(OperationCanceledException){throw;}
        catch(Exception error)when(error is not OutOfMemoryException){throw new InvalidDataException("Calendar could not be imported. Check dates, time zones and recurrence limits.");}
    }
}
