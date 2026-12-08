#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the language-service checks in <c>test_written_localization</c>:
    /// the selector lists all 17 languages, the bundled script fonts contain representative glyphs,
    /// right-to-left is reported only for Arabic and Hebrew, and every language can be applied and
    /// round-tripped back to English. Not ported here (tracked in docs/PHASE15_PARITY_REPORT.md): the
    /// checks that drive the Tokyo cutscene, victory scorecard, roster and loading screen through a live
    /// language change, because those Unity screens need their own fixtures.
    /// </summary>
    public sealed class Phase15LocalizationTests
    {
        private GameObject? _host;
        private LocaleService? _locale;

        /// <summary>Creates and initializes a throwaway locale service (English startup presentation).</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _host = new GameObject("LocaleHost");
            _locale = _host.AddComponent<LocaleService>();
            _locale.Initialize();
            yield return null;
        }

        /// <summary>Destroys the service so its font fallback changes are restored (OnDestroy).</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_host != null) Object.Destroy(_host);
            yield return null;
        }

        [Test]
        public void SelectorExposesAllSeventeenLanguages()
        {
            Assert.That(_locale!.GetLanguages().Count, Is.EqualTo(17));
        }

        [Test]
        public void EveryLanguageResolvesToItselfAndHasAFontFile()
        {
            foreach (string key in _locale!.GetLanguages().Values)
            {
                Assert.That(_locale.Canonical(key), Is.EqualTo(key), key);
                Assert.That(AssetPaths.Exists(_locale.FontPath(key)), Is.True, $"font for {key}");
            }
        }

        [Test]
        public void OnlyArabicAndHebrewAreRightToLeft()
        {
            foreach (string key in _locale!.GetLanguages().Values)
                Assert.That(_locale.IsRtl(key), Is.EqualTo(key == "arabic" || key == "hebrew"), key);
        }

        [Test]
        public void ScriptFontsHaveRepresentativeGlyphs()
        {
            var samples = new (string Language, string Text)[]
            {
                ("arabic", "مرحبا"), ("hebrew", "שלום"), ("thai", "ภาษาไทย"), ("japanese", "東京記憶"),
                ("korean", "기억"), ("mandarin", "记忆"), ("traditionalchinese", "記憶"),
            };
            foreach ((string language, string text) in samples)
            {
                TMP_FontAsset? font = AssetPaths.LoadTmpFont(_locale!.FontPath(language));
                Assert.That(font, Is.Not.Null, language);
                foreach (char character in text)
                    Assert.That(font!.HasCharacter(character, searchFallbacks: true, tryAddCharacter: true), Is.True, $"{language}: U+{(int)character:X4}");
            }
        }

        [Test]
        public void ApplyingEveryLanguageAndReturningToEnglishRestoresTheCatalog()
        {
            string englishTitle = _locale!.Translate("MISSION_12_TITLE");
            foreach (string key in _locale.GetLanguages().Values)
            {
                _locale.ApplyLocale(key);
                Assert.That(_locale.Language.Key, Is.EqualTo(key), key);
            }
            _locale.ApplyLocale("english");
            Assert.That(_locale.Language.Key, Is.EqualTo("english"));
            Assert.That(_locale.Translate("MISSION_12_TITLE"), Is.EqualTo(englishTitle));
        }

        [Test]
        public void LanguageChangeRaisesTheEventWithTheCanonicalKey()
        {
            string? seen = null;
            _locale!.LanguageChanged += key => seen = key;
            _locale.ApplyLocale("german");
            Assert.That(seen, Is.EqualTo("german"));
        }
    }
}
