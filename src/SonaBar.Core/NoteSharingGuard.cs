using System.Text.RegularExpressions;

namespace SonaBar.Core;

public static class NoteSharingGuard
{
    private static readonly Regex Secrets=new(@"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----|\bsk-[A-Za-z0-9_-]{20,}|\bgh[pousr]_[A-Za-z0-9_]{20,}|\bAKIA[A-Z0-9]{16}\b|\bBearer\s+[A-Za-z0-9._~+/-]{16,}|\b(?:password|passwd|api[_ -]?key|access[_ -]?token|client[_ -]?secret)\s*[:=]\s*\S+",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50));
    public static bool CanShare(MeetingNote note)
    {
        try{return !Secrets.IsMatch(string.Join('\n',note.Title,note.Folder,note.Tags,note.Transcript,note.Summary,note.KeyPoints,note.Decisions,note.ActionItems));}
        catch(RegexMatchTimeoutException){return false;}
    }
}
