using System.Collections;
using AxiomForce;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 5f: the audible layer of <see cref="GodotAudioStreamPlayer"/>. Each playback the timing model starts gets a
    /// Unity <see cref="AudioSource"/> with the stream's clip, starting at the gapless trim, and the source stops when
    /// the model drops the playback. UNITY PORT TEST (Phase 5f, new).
    /// </summary>
    public class GodotAudioVoiceTests
    {
        private bool _drive, _audible;

        /// <summary>Steps audio by hand with sound on, as the game would but without Unity's update loop.</summary>
        [SetUp]
        public void SetUp()
        {
            _drive = GodotAudio.DriveFromUpdate;
            _audible = GodotAudio.Audible;
            GodotAudio.DriveFromUpdate = false;
            GodotAudio.Audible = true;
            GodotAudio.Reset();
            GodotAudio.ResetBuses();
        }

        /// <summary>Puts the switches back.</summary>
        [TearDown]
        public void TearDown()
        {
            GodotAudio.DriveFromUpdate = _drive;
            GodotAudio.Audible = _audible;
            GodotAudio.Reset();
        }

        /// <summary>
        /// Play starts a voice on the stream's clip at the trimmed first sample; stop fades it over one mix step (as
        /// Godot does) and the source stops once the fade is done.
        /// </summary>
        [UnityTest]
        public IEnumerator VoiceFollowsPlayAndStop()
        {
            var go = new GameObject("Player");
            go.SetActive(false);
            var player = go.AddComponent<GodotAudioStreamPlayer>();
            var stream = GodotAudioStream.Load("res://assets/audio/english/m03.fragment3.mp3");
            Assert.That(stream, Is.Not.Null);
            Assert.That(stream!.ClipStartSample, Is.EqualTo(2257), "tagged MP3: Godot's audio starts after the tag frame and delays");
            player.Stream = stream;
            player.Bus = "Voice";
            go.SetActive(true);
            try
            {
                player.Play();
                GodotAudio.MixFrame();
                var src = Lane(go, "Voice0A");
                Assert.That(src.clip, Is.SameAs(stream.Clip));
                Assert.That(src.timeSamples, Is.EqualTo(2257));
                Assert.That(src.GetComponent<GodotAudioVoiceFilter>(), Is.Not.Null);
                yield return null;
                Assert.That(src.isPlaying, Is.True);

                player.Stop();
                GodotAudio.MixFrame();   // the server drops the stopped playback in this mix; the voice starts fading
                Assert.That(player.Playing, Is.False);
                double until = Time.realtimeSinceStartupAsDouble + 1.0;
                while (src.isPlaying && Time.realtimeSinceStartupAsDouble < until)
                {
                    yield return null;
                    GodotAudio.MixFrame();
                }
                Assert.That(src.isPlaying, Is.False, "the source stops when the fade is done (or after 0.1 s at most)");
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        /// <summary>
        /// A looping stream plays gaplessly: lane A is scheduled to end at Godot's loop end and lane B is set up to start
        /// the next pass from the loop point at that moment (not from the clip's end or its MP3 padding).
        /// </summary>
        [UnityTest]
        public IEnumerator LoopingStreamSchedulesTheNextPass()
        {
            var go = new GameObject("Player");
            go.SetActive(false);
            var player = go.AddComponent<GodotAudioStreamPlayer>();
            var stream = GodotAudioStream.Load("res://assets/audio/english/m03.fragment3.mp3")!;
            stream.Loop = true;
            stream.LoopOffset = 0.25;
            player.Stream = stream;
            go.SetActive(true);
            try
            {
                player.Play();
                GodotAudio.MixFrame();
                var a = Lane(go, "Voice0A");
                var b = Lane(go, "Voice0B");
                Assert.That(a.clip, Is.SameAs(stream.Clip));
                Assert.That(b.clip, Is.SameAs(stream.Clip), "the next pass is prepared on the second lane");
                int loopStart = stream.ClipStartSample + (int)(stream.Info.SampleRate * 0.25);
                Assert.That(b.timeSamples, Is.EqualTo(loopStart), "the next pass starts at the loop point");
                yield return null;
                Assert.That(a.isPlaying, Is.True);
            }
            finally
            {
                stream.Loop = false;
                stream.LoopOffset = 0;
                Object.Destroy(go);
            }
        }

        /// <summary>
        /// The owner's listening screen builds its three players on the right buses with their streams, the music is set
        /// to loop as the game's music is, and it runs a few frames without errors.
        /// </summary>
        [UnityTest]
        public IEnumerator ListeningTestBuildsItsPlayers()
        {
            GodotAudio.DriveFromUpdate = true;
            var go = new GameObject("Listening");
            try
            {
                go.AddComponent<AudioListeningTest>();
                var players = go.GetComponentsInChildren<GodotAudioStreamPlayerBase>();
                Assert.That(players, Has.Length.EqualTo(3));
                foreach (var p in players) Assert.That(p.Stream, Is.Not.Null, p.name + " has its stream");
                Assert.That(players[0].Bus, Is.EqualTo("Music"));
                Assert.That(players[0].Stream!.Loop, Is.True, "the music loops, as global.gd sets it");
                Assert.That(players[1].Bus, Is.EqualTo("Voice"));
                players[0].Play();
                for (int i = 0; i < 5; i++) yield return null;
                Assert.That(players[0].Playing, Is.True);
            }
            finally
            {
                Object.Destroy(go);
            }
            yield return null;
        }

        /// <summary>Calls the filter's audio callback (private, as Unity requires) on a buffer.</summary>
        private static void Run(GodotAudioVoiceFilter f, float[] data, int channels) =>
            typeof(GodotAudioVoiceFilter).GetMethod("OnAudioFilterRead", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(f, new object[] { data, channels });

        /// <summary>
        /// Godot's fade-out: a linear ramp from full volume to 0 over 512 frames, silence after it, and full volume again
        /// once the fade is reset.
        /// </summary>
        [Test]
        public void FilterFadesOutOverOneMixStep()
        {
            var go = new GameObject("Filter");
            try
            {
                var f = go.AddComponent<GodotAudioVoiceFilter>();
                f.FadeOut();
                var buf = Ones(400 * 2);
                Run(f, buf, 2);
                Assert.That(buf[0], Is.EqualTo(1f));
                Assert.That(buf[256 * 2], Is.EqualTo(0.5f).Within(1e-6f), "half way down after 256 of 512 frames");
                Assert.That(f.FadeDone, Is.False);
                buf = Ones(400 * 2);
                Run(f, buf, 2);
                Assert.That(buf[(511 - 400) * 2], Is.EqualTo(1f / 512f).Within(1e-6f), "the ramp continues across buffers");
                Assert.That(buf[(512 - 400) * 2 + 1], Is.EqualTo(0f));
                Assert.That(f.FadeDone, Is.True);
                buf = Ones(64);
                Run(f, buf, 2);
                Assert.That(buf, Is.All.EqualTo(0f), "silent after the fade");
                f.ResetFade();
                buf = Ones(64);
                Run(f, buf, 2);
                Assert.That(buf, Is.All.EqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// The limiter runs on mono and 5.1 output too: a loud signal ends up under the ceiling in the channels that carry
        /// the stereo pair, and the extra surround channels get the average gain.
        /// </summary>
        [TestCase(1)]
        [TestCase(6)]
        public void FilterLimitsEveryOutputLayout(int channels)
        {
            var go = new GameObject("Filter");
            try
            {
                var f = go.AddComponent<GodotAudioVoiceFilter>();
                f.SetLimiter(new AxiomForce.GodotCompat.GodotHardLimiter(48000, -1f));
                f.SetGains(2f, 2f, 1f);
                float ceiling = Mathf.Pow(10f, -1f / 20f);
                const int frames = 4800;
                var buf = new float[frames * channels];
                for (int i = 0; i < buf.Length; i++) buf[i] = 0.9f;
                Run(f, buf, channels);
                // After the 2 ms attack the limited channels hold at or under the ceiling (the 1.8 input is far over it).
                for (int fr = 480; fr < frames; fr++)
                {
                    Assert.That(buf[fr * channels], Is.LessThanOrEqualTo(ceiling + 1e-4f), "frame " + fr);
                    if (channels > 1) Assert.That(buf[fr * channels + 1], Is.LessThanOrEqualTo(ceiling + 1e-4f));
                }
                if (channels == 6) Assert.That(buf[frames * channels - 1], Is.EqualTo(1.8f).Within(1e-5f), "an extra channel gets the average gain");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static float[] Ones(int n)
        {
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = 1f;
            return a;
        }

        /// <summary>The lane's AudioSource, found by its GameObject name under the player.</summary>
        private static AudioSource Lane(GameObject player, string name)
        {
            foreach (var s in player.GetComponentsInChildren<AudioSource>())
                if (s.gameObject.name == name) return s;
            Assert.Fail("no lane " + name);
            return null!;
        }
    }
}
