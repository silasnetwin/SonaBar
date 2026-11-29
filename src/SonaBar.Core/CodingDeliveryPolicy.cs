namespace SonaBar.Core;

public static class CodingDeliveryPolicy
{
    public static ApplicationProfile For(AppSettings settings,string application,string text)
    {
        var profile=settings.ProfileFor(application);if(!settings.VibeActive(application))return profile;
        var app=application.ToLowerInvariant();
        if(app is "windowsterminal.exe" or "cmd.exe" or "powershell.exe" or "pwsh.exe" or "code.exe" or "cursor.exe" or "devenv.exe")
            if(text.Any(char.IsControl)||text.Contains('\u2028')||text.Contains('\u2029'))throw new InvalidDataException("Multiline or control text is not inserted into a coding/terminal target automatically. Your transcript is available to copy and review.");
        return profile with{PressEnter=false};
    }
}
