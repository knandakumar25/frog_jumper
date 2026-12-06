#nullable enable
namespace AxiomForce
{
    /// <summary>Localized world labels using stable English-source aliases.</summary>
    public static class WorldText
    {
        public static string Get(string source)
        {
            if (LocaleService.Instance == null || string.IsNullOrEmpty(source)) return source;
            string translated = LocaleService.Instance.Translate(source);
            return string.IsNullOrEmpty(translated) ? source : translated;
        }
    }
}
