using System.Text.RegularExpressions;
namespace SonaBar.Core;

public static class SpeechCleanup
{
    /// <summary>Restores only approved capitalization. Never guesses a similar-sounding word.</summary>
    public static string UseDictionarySpelling(string text,IEnumerable<string> words)
    {
        if(text.Contains('`'))return text;
        var vocabulary=words.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim())
            .Where(x=>x.Length<=128).Distinct(StringComparer.OrdinalIgnoreCase).Take(1000)
            .OrderByDescending(x=>x.Length).ToDictionary(x=>x,StringComparer.OrdinalIgnoreCase);
        if(vocabulary.Count==0)return text;
        static bool Identifier(char value)=>char.IsLetterOrDigit(value)||value is '_' or '/' or '\\' or '@' or '-' or '.';
        try
        {
            return Regex.Replace(text,string.Join('|',vocabulary.Keys.Select(Regex.Escape)),match=>
            {
                var end=match.Index+match.Length;
                if(match.Index>0&&Identifier(text[match.Index-1]))return match.Value;
                if(end<text.Length&&Identifier(text[end])&&!(text[end]=='.'&&(end+1==text.Length||char.IsWhiteSpace(text[end+1]))))return match.Value;
                return vocabulary.TryGetValue(match.Value,out var spelling)?spelling:match.Value;
            },RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50));
        }
        catch(RegexMatchTimeoutException){return text;}
    }

    /// <summary>Explicit German punctuation commands, enabled separately from inferred formatting.</summary>
    public static string ExpandSpokenPunctuation(string text)
    {
        if(text.IndexOfAny(['"','„','“','`','/','\\','@','=','{','}'])>=0 ||
            Regex.IsMatch(text,@"\b(?:Wort|Wörter|Ausdruck|Beispiel|Satzzeichen)\b",RegexOptions.IgnoreCase))return text;
        try{return Regex.Replace(text,@"(?<before>[\p{L}\p{N}]+)\s+(?<mark>punkt|komma|fragezeichen|ausrufezeichen)(?:\s+(?<next>[\p{L}\p{N}]+)|$)",match=>
        {
            var before=match.Groups["before"].Value;
            var next=match.Groups["next"].Value;
            if(Regex.IsMatch(before,@"^(?:der|den|dem|ein|einen|einem|kein|am|im|dieser|diesem|dieses)$",RegexOptions.IgnoreCase))return match.Value;
            // Decimal/version notation is ambiguous. Keep the spoken source rather than guessing.
            if(Regex.IsMatch(before,"^"+Number+"$",RegexOptions.IgnoreCase)&&Regex.IsMatch(next,"^"+Number+"$",RegexOptions.IgnoreCase))return match.Value;
            var mark=match.Groups["mark"].Value.ToLowerInvariant() switch{"komma"=>",","fragezeichen"=>"?","ausrufezeichen"=>"!",_=>"."};
            if(mark!=","&&next.Length>0&&!next.Skip(1).Any(char.IsUpper))next=char.ToUpperInvariant(next[0])+next[1..];
            return before+mark+(next.Length>0?" "+next:"");
        },RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50));}
        catch(RegexMatchTimeoutException){return text;}
    }

    private const string Number = @"(?:\d{1,3}(?::\d{2})?|null|eins|ein|eine|zwei|drei|vier|fünf|sechs|sieben|acht|neun|zehn|elf|zwölf|dreizehn|vierzehn|fünfzehn|sechzehn|siebzehn|achtzehn|neunzehn|zwanzig)";
    private const string Marker = @"\s*[,;–—-]?\s*(?:(?:ähm?|ey|ei|oh)\s*[,;]?\s*)?(?:ich\s+mein(?:e|te)?|nein|sorry)\s*[,;]?\s*";
    private const string Day = @"(?:Montag|Dienstag|Mittwoch|Donnerstag|Freitag|Samstag|Sonntag)";
    public static string Correct(string text)
    {
        // Do not rewrite quoted examples, code, or explanations of correction markers.
        if (text.IndexOfAny(['"', '„', '“', '`']) >= 0 || Regex.IsMatch(text, @"\b(?:Beispiel|Wort|Ausdruck|phrase)\b", RegexOptions.IgnoreCase)) return text;
        text = Regex.Replace(text, @"\b(?<prefix>um\s+)" + Number + @"(?:\s+Uhr)?" + Marker + @"(?:um\s+)?(?<new>" + Number + @"(?:\s+Uhr)?)(?![\p{L}\d])", m => m.Groups["prefix"].Value + m.Groups["new"].Value, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\b(?<prefix>am\s+)" + Day + Marker + @"(?:am\s+)?(?<new>" + Day + @")(?=\s*(?:[.!?,;]|$|um\s))", m => m.Groups["prefix"].Value + m.Groups["new"].Value, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\b(?<prefix>(?:ich\s+)?(?:brauche|benötige|bestelle)\s+)" + Number + Marker + @"(?<new>" + Number + @")(?=\s+(?:Stück|Euro|Kilogramm|Gramm|Liter|Meter|Minuten|Stunden)\b)", m => m.Groups["prefix"].Value + m.Groups["new"].Value, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\b(?<prefix>(?:mein\s+Name\s+ist|ich\s+heiße)\s+)[\p{L}]+" + Marker + @"(?<new>[\p{L}]+)(?=\s*(?:[.!?]|$))", m => m.Groups["prefix"].Value + m.Groups["new"].Value, RegexOptions.IgnoreCase);
        return text;
    }

    public static string RemoveUnambiguousFillers(string text)
    {
        if (Regex.IsMatch(text, @"\b(?:Wort|word|phrase|Ausdruck|Beispiel|filler)\b", RegexOptions.IgnoreCase)) return text;
        if (text.IndexOfAny(['"', '„', '“', '`', '=', '{', '}', '/']) >= 0) return text;
        text = Regex.Replace(text, @"^(?:ähm?|uhm?|erm)\s*[,;]\s*", "", RegexOptions.IgnoreCase);
        // "um" is also a German preposition. Commas or speech pauses do not make it a safe filler.
        text = Regex.Replace(text, @",\s*(?:ähm?|uhm?|erm)\s*,\s*", ", ", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"(?<![\p{L}\p{N}_])(?:ähm?|uhm?|erm)(?![\p{L}\p{N}_])", "", RegexOptions.IgnoreCase);
        return TextProcessing.Clean(text).TrimStart(',', ';', ' ');
    }

    public static string AddSentencePunctuation(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.IndexOfAny(['\n', '\r', '`', '{', '}', '[', ']', ';', '=', '\\', '/', '@', '"', '„', '“']) >= 0) return text;
        if (Regex.Matches(text, @"[\p{L}]+").Count < 3) return text;
        var first = Regex.Match(text, @"^[\p{L}]+");
        if (first.Success && !first.Value.Skip(1).Any(char.IsUpper)) text = char.ToUpperInvariant(text[0]) + text[1..];
        if (char.IsLetterOrDigit(text[^1])) text += ".";
        return text;
    }
}
