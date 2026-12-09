#nullable enable
using System;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The accounts API and website base addresses the game uses for sign-in, saves, leaderboards and the
    /// account-deletion page.
    /// </summary>
    /// <remarks>
    /// <para>Each address is the first one set, in this order:</para>
    /// <list type="number">
    /// <item>the environment variable (<c>AXIOM_API_BASE_URL</c>, <c>AXIOM_WEBSITE_URL</c>), for local and test runs;</item>
    /// <item><c>Resources/ServiceEndpoints.json</c> (<c>{"api": "...", "website": "..."}</c>), filled in with the live
    /// production addresses before a release export;</item>
    /// <item>the local development services (API and website), only in the Editor and in development builds.</item>
    /// </list>
    /// <para>A release build with nothing configured gets empty addresses. Sign-in then fails as a connection error
    /// and the deletion button reports that the website could not be opened. A store build therefore never ships
    /// pointing at a development server (App Store guideline 2.1).</para>
    /// </remarks>
    public static class ServiceEndpoints
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Compiled only into Editor and development builds: the local API and website servers.
        private const string DevelopmentApi = "http://localhost:8000/api";
        private const string DevelopmentWebsite = "http://localhost:5173";
#else
        private const string? DevelopmentApi = null;
        private const string? DevelopmentWebsite = null;
#endif

        private static Endpoints? _file;

        /// <summary>The accounts API base address, including its <c>/api</c> suffix, or empty when not configured.</summary>
        public static string Api => AccountLinks.FirstConfigured(
            Environment.GetEnvironmentVariable("AXIOM_API_BASE_URL"), File.api, DevelopmentApi);

        /// <summary>The website base address, or empty when not configured.</summary>
        public static string Website => AccountLinks.FirstConfigured(
            Environment.GetEnvironmentVariable("AXIOM_WEBSITE_URL"), File.website, DevelopmentWebsite);

        /// <summary>The build-time endpoints file, read once; a missing or malformed file counts as empty.</summary>
        private static Endpoints File => _file ??= Parse(Resources.Load<TextAsset>("ServiceEndpoints")?.text);

        /// <summary>Reads the endpoints JSON. Separate so tests can check it without the Resources file.</summary>
        internal static Endpoints Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new Endpoints();
            try { return JsonUtility.FromJson<Endpoints>(json) ?? new Endpoints(); }
            catch (ArgumentException) { return new Endpoints(); }
        }

        /// <summary>The shape of <c>Resources/ServiceEndpoints.json</c>.</summary>
        [Serializable]
        internal sealed class Endpoints
        {
            /// <summary>The live accounts API base address, for example <c>https://host/api</c>.</summary>
            public string api = "";
            /// <summary>The live website base address, for example <c>https://host</c>.</summary>
            public string website = "";
        }
    }
}
