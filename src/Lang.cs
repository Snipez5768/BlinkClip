namespace BlinkClip;

/// <summary>
/// The language of everything BlinkClip writes on the screen: English unless the user picked German. Both texts stand
/// side by side where they are used, <c>Loc("Paste", "Einfügen")</c>, so neither can be forgotten.
/// </summary>
internal static class Lang
{
    public const string En = "en", De = "de";

    public static bool German { get; private set; }

    public static void From(Settings s) => German = s.Language == De;

    public static string Loc(string en, string de) => German ? de : en;

#if DEBUG
    /// <summary>the tests know the German words; BLINKCLIP_LANG=en draws the previews in English</summary>
    public static void ForTests() => German = Environment.GetEnvironmentVariable("BLINKCLIP_LANG") != En;
#endif
}
