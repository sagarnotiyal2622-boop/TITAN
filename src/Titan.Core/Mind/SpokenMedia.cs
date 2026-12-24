using System.Text.RegularExpressions;

namespace Titan.Core.Mind;

// Only whole media commands are handled here. Never rewrite text intended for messages or dictation.
internal static class SpokenMedia
{
    const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    const string Tube = @"(?:you ?tube|य[ूु] ?ट्?[य]?[ूु]ब|यूट्टूब|यूटूब|यू ट्यूब)";
    const string Start = @"^(?:(?:एक काम करो|अरे|प्लीज|please|मेरे लिए|mere liye)[ ,]+){0,2}";
    const string Open = @"(?:open|योपन|ओपन|अपन|चालू|शुरू)(?: कर दो| करो| karo| kar do)?|खॉलो|खलो|खालो|खोलो|खोल दो|kholo|khol do";
    const string End = @"[,.!?।]*$";
    static readonly Regex Home = new(Start + $@"(?:{Tube}[ ,।]+(?:को )?(?:{Open})|(?:open|launch|खोलो) {Tube})" + End, Flags);
    static readonly Regex Play = new(Start + $@"(?:(?<site>{Tube})(?: पर| पे| pe| par| में| on| (?:{Open})[ ,]+(?:और|and|aur))? )?(?<song>.+?) ?(?:चलाओ|चलाो|चला दो|लगाओ|लगा दो|प्ले करो|chalao|chala do|lagao|play karo|play कर दो)" + End, Flags);
    static readonly Regex Generic = new(@"^(?:(?:मुझे|मेरे लिए|कोई भी|एक|कोई|अच्छा|सा|हिंदी|पॉपुलर|पोपलर|popular|any|a|some|koi|bhi|ek|accha|sa|hindi) )*(?:गाना|गाने|सॉन्ग|सांग|सॉंग|म्यूजिक|गाना बजाओ|song|music|gana|gaana|gaane)$", Flags);
    static readonly Regex Search = new(Start + Tube + @" (?:पर|पे|pe|par) (?<term>.+?) (?:सर्च करो|खोजो|ढूंढो|search karo)" + End, Flags);
    public static Intent? Parse(string text, string lang)
    {
        if (text.StartsWith("tell me about ", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("what ", StringComparison.OrdinalIgnoreCase)) return null;
        if (text.TrimEnd('।','.',',','?','!') == "गाना चलाओ") return null; // resume if available
        if (Regex.IsMatch(text, @"(?:^| )(?:मत|नहीं|don't|do not) (?:चलाओ|खोलो|चला|play|open)", Flags))
            return new("media.decline", lang, []);
        if (Home.IsMatch(text)) return new("app.open", lang, new() { ["app"] = "youtube" });
        if (Search.Match(text) is { Success: true } search)
            return new("search", lang, new() { ["where"] = "youtube", ["q"] = search.Groups["term"].Value });
        var m = Play.Match(text);
        if (m.Success)
        {
            var song = m.Groups["song"].Value.Trim(' ', ',');
            if (Generic.IsMatch(song)) return Popular(lang);
            if (song.Length == 0 || Regex.IsMatch(song, @"(?:^| )(?:और|and|aur|लेटेस्ट|latest|नया|नई|नयी|नहीं|मत|don't|not)(?: |$)", Flags)) return null;
            if (m.Groups["site"].Success || Regex.IsMatch(song, @" (?:गाना|सॉन्ग|सांग|song|gaana|gana)$", Flags))
                return new("youtube", lang, new() { ["q"] = song });
        }
        if (Regex.IsMatch(text, Start + @"(?:play (?:a |some |any )?(?:popular )?(?:song|music)|(?:कोई )?गाना बजाओ|(?:YouTube पर )?कोई भी एक पोपलर सुंजलाओ|कोई भी सुरंचलाओ जो पोपलर सुरंगो)" + End, Flags))
            return Popular(lang);
        return null;
    }

    static Intent Popular(string lang) => new("youtube", lang, new() { ["q"] = "popular Hindi songs", ["mix"] = "1" });
}
