#nullable enable
using NUnit.Framework;

namespace AxiomForce.Tests
{
    /// <summary>Regression coverage for the public leaderboard response states and endpoint ordering.</summary>
    public sealed class FrontEndLeaderboardTests
    {
        /// <summary>Distinguishes a valid empty board from transport failure and tolerates the reference's malformed-body state.</summary>
        [Test]
        public void EmptyAndUnavailableAreDistinct()
        {
            Assert.That(FrontEndLeaderboard.Parse(null), Is.Null);
            Assert.That(FrontEndLeaderboard.Parse("[]"), Is.Empty);
            Assert.That(FrontEndLeaderboard.Parse("{}"), Is.Empty);
            Assert.That(FrontEndLeaderboard.Parse("not JSON"), Is.Empty);
        }

        /// <summary>Keeps the server order, preserves literal usernames, and ignores fields outside the board contract.</summary>
        [Test]
        public void ParsesPublicRowsInServerOrder()
        {
            const string response = "[{\"rank\":1,\"username\":\"<b>First</b>\",\"score\":2147483650,\"level\":8},"
                + "null,{\"rank\":2,\"username\":\"Second\",\"score\":1200,\"id\":42}]";
            var entries = FrontEndLeaderboard.Parse(response);
            Assert.That(entries, Is.EqualTo(new[]
            {
                new FrontEndLeaderboard.Entry(1, "<b>First</b>", 2147483650L),
                new FrontEndLeaderboard.Entry(2, "Second", 1200)
            }));
        }
    }
}
