namespace SonaBar.Core;

public sealed record CalendarMeeting(string Id,string Title,DateTimeOffset Start,DateTimeOffset End,bool AllDay)
{
    public string When=>AllDay?Start.ToLocalTime().ToString("ddd, d MMM · all day"):Start.ToLocalTime().ToString("ddd, d MMM · HH:mm");
    public override string ToString()=>"Calendar meeting";
}
public sealed record ConnectorStatus(string Id,bool Connected,string Permission,DateTimeOffset? LastSync,string Message);
public interface IOptionalConnector
{
    ConnectorStatus Status {get;}
    Task SynchronizeAsync(CancellationToken token);
    void Disconnect();
}
public sealed record CalendarConnection(string Source,bool Display,bool Reminders,DateTimeOffset Synced,DateTimeOffset Through,CalendarMeeting[] Meetings);
public sealed record PublicRepository(string FullName,string Language,string DefaultBranch,int Stars,DateTimeOffset Synced);
