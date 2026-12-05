using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>The shared Godot procedural tone generator and round-robin player pool for UI and combat.</summary>
    internal sealed class ProceduralSoundPool
    {
        private const int SampleRate = 44100;
        private readonly GodotAudioStreamPlayer[] _players;
        private readonly List<AudioClip> _clips = new();
        private int _nextPlayer;

        /// <summary>Registers bounded, non-positional players on Master in the owner's hierarchy.</summary>
        internal ProceduralSoundPool(Transform owner, string playerPrefix, int size, float gainDb)
        {
            _players = new GodotAudioStreamPlayer[size];
            for (int i = 0; i < size; i++)
            {
                var child = new GameObject(playerPrefix + i);
                child.SetActive(false);
                child.transform.SetParent(owner, false);
                var player = child.AddComponent<GodotAudioStreamPlayer>();
                player.Bus = "Master";
                player.VolumeDb = gainDb;
                _players[i] = player;
                child.SetActive(true);
            }
        }

        /// <summary>Builds one mono PCM16 tone with a linear frequency sweep and a sine amplitude envelope.</summary>
        internal GodotAudioStream CreateTone(string name, float fromHz, float toHz, float seconds, float amplitude)
        {
            int frames = (int)(SampleRate * seconds);
            var samples = new byte[frames * 2];
            float phase = 0f;
            for (int i = 0; i < frames; i++)
            {
                float t = (float)i / frames;
                float frequency = Mathf.Lerp(fromHz, toHz, t);
                float envelope = Mathf.Sin(t * Mathf.PI);
                phase += 2f * Mathf.PI * frequency / SampleRate;
                float sample = Mathf.Sin(phase) * envelope * amplitude;
                short pcm = (short)Mathf.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);
                samples[2 * i] = (byte)pcm;
                samples[2 * i + 1] = (byte)(pcm >> 8);
            }

            var stream = GodotAudioStream.FromPcm16(samples, SampleRate, false, name);
            _clips.Add(stream.Clip!);
            return stream;
        }

        /// <summary>Plays at once on the next lane. Reusing a lane cuts only the tone already on that lane.</summary>
        internal void Play(GodotAudioStream stream)
        {
            var player = _players[_nextPlayer];
            if (!player.isActiveAndEnabled) return;
            _nextPlayer = (_nextPlayer + 1) % _players.Length;
            player.Stream = stream;
            player.Play();
        }

        /// <summary>Releases the pool and its generated clips when the owning manager is destroyed.</summary>
        internal void Release()
        {
            foreach (var player in _players)
            {
                if (player == null) continue;
                player.Stop();
                Object.Destroy(player.gameObject);
            }

            foreach (var clip in _clips)
                Object.Destroy(clip);
        }
    }
}
