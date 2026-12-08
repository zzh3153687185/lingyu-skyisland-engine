using System;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Presentation of an approved story string. Dialogue timing and commands stay in DawnSession.</summary>
internal sealed record DawnStoryPage(string Speaker, string Narrative, string Guidance, string? Illustration, bool IsElder)
{
    internal static DawnStoryPage Read(string key)
    {
        string text = DawnText.Get(key).Replace("\r", string.Empty);
        string speaker = DawnText.Get("ExhibitNarration");
        // In the found book and key descriptions, an inline colon introduces
        // manuscript text. It does not turn the preceding words into a speaker name.
        if (key is not "DialogueBookTaken" and not "DialogueKey")
        {
            int colon = text.IndexOf('：');
            int endOfLine = text.IndexOf('\n');
            if (colon > 0 && (endOfLine < 0 || colon < endOfLine))
            {
                speaker = text[..colon];
                text = text[(colon + 1)..];
            }
        }
        int paragraph = text.LastIndexOf("\n\n", StringComparison.Ordinal);
        string narrative = paragraph < 0 ? text : text[..paragraph];
        string guidance = paragraph < 0 ? string.Empty : text[(paragraph + 2)..];
        string? illustration = key switch
        {
            "DialogueBookTaken" => "Demo/Dawn/Art/book-v1.png",
            "DialogueKey" => "Demo/Dawn/Art/ancient-key-v1.png",
            "DialogueTalisman" => "Demo/Dawn/Art/ancient-talisman-v1.png",
            _ => null
        };
        return new(speaker, narrative, guidance, illustration,
            key is "DialogueWake" or "DialogueBook" or "DialogueHome" or "DialoguePower" or "DialogueFlight" or "DialogueSeal");
    }
}
