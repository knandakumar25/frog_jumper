#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AxiomForce
{
    /// <summary>How to sign in: as the earlier player, with an Epic account, or as a guest of this device.</summary>
    internal enum PlatformSignIn { Remembered, Epic, Guest }

    /// <summary>A player as Epic knows them.</summary>
    internal sealed record PlatformPlayer(string Id, string Name, bool IsGuest);

    /// <summary>
    /// Epic's sign-in, cloud files and campaign score leaderboard. The optional Epic assembly implements
    /// it, so the game still compiles without the plugin.
    /// </summary>
    internal interface IPlatformServices : ICloudFiles
    {
        /// <summary>The player Epic has signed in, or null.</summary>
        PlatformPlayer? Player { get; }
        /// <summary>The player who last signed in on this computer and has not signed out, or null.</summary>
        PlatformPlayer? Remembered { get; }
        /// <summary>Signs in; false when it did not happen.</summary>
        Task<bool> SignInAsync(PlatformSignIn how);
        /// <summary>Signs out and forgets the remembered player.</summary>
        Task SignOutAsync();
        /// <summary>Deletes the player's cloud files (and a guest's device sign-in), then signs out.</summary>
        Task<bool> DeleteDataAsync();
        /// <summary>Records a campaign score; the leaderboard keeps the highest.</summary>
        Task<bool> SubmitScoreAsync(long score);
        /// <summary>The top of the leaderboard, or null when it cannot be read.</summary>
        Task<IReadOnlyList<FrontEndLeaderboard.Entry>?> QueryBoardAsync();
        /// <summary>Updates the player's localized rich presence template when signed in with an Epic account.</summary>
        void SetPresence(string templateId, IReadOnlyDictionary<string, string>? parameters = null) { }
    }

    /// <summary>Where the Epic assembly registers itself.</summary>
    internal static class PlatformServices
    {
        /// <summary>Creates the platform when its settings exist; unset without the plugin.</summary>
        internal static Func<IPlatformServices?>? Factory { get; set; }
    }
}
