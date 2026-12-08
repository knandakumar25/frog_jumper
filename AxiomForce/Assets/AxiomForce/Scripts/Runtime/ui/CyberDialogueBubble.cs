using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Holographic speech terminal for AXIOM-7 matching the original's <c>CyberDialogueBubble.cs</c>:
    /// optional SpriteCook frame/pointer textures, shader telemetry, audio visualizer bars,
    /// typewriter reveal, and procedural teletype blips.
    /// </summary>
    public sealed class CyberDialogueBubble : MonoBehaviour
    {
        public event Action? LineCompleted;
        public event Action? AdvanceRequested;

        public float TypewriterSpeed = 0.024f;
        public bool EnableTypingSound = true;

        private RawImage? _frameBackground;
        private RawImage? _holoPointer;
        private RawImage? _avatarIcon;
        private TMP_Text? _speakerLabel;
        private TMP_Text? _channelLabel;
        private TMP_Text? _dialogueLabel;
        private GameObject? _advancePrompt;
        private readonly List<RectTransform> _visualizerBars = new();
        private AxAudioStreamPlayer? _typewriterAudioPlayer;
        private AudioClip? _blipClip;

        private bool _isTyping;
        private float _typewriterTimer;
        private int _currentCharIndex;
        private int _totalCharCount;
        private float _time;

        /// <summary>True while characters are still being revealed.</summary>
        public bool IsTyping => _isTyping;

        private void Awake()
        {
            _frameBackground = transform.Find("FrameBackground")?.GetComponent<RawImage>();
            _holoPointer = transform.Find("HoloPointer")?.GetComponent<RawImage>();
            _avatarIcon = transform.Find("ContentMargin/VBoxContainer/HeaderBar/AvatarIcon")?.GetComponent<RawImage>();
            _speakerLabel = transform.Find("ContentMargin/VBoxContainer/HeaderBar/HeaderInfoVBox/StatusLineHBox/SpeakerNameLabel")?.GetComponent<TMP_Text>();
            _channelLabel = transform.Find("ContentMargin/VBoxContainer/HeaderBar/HeaderInfoVBox/ChannelLabel")?.GetComponent<TMP_Text>();
            _dialogueLabel = transform.Find("ContentMargin/VBoxContainer/DialogueLabel")?.GetComponent<TMP_Text>();
            _advancePrompt = transform.Find("ContentMargin/VBoxContainer/FooterBar/PromptIndicator")?.gameObject;

            if (_frameBackground != null)
                _frameBackground.texture = OptionalArt.Texture("app://assets/textures/cyber_speech_frame.png");
            if (_holoPointer != null)
                _holoPointer.texture = OptionalArt.Texture("app://assets/textures/cyber_speech_pointer.png");

            var viz = transform.Find("ContentMargin/VBoxContainer/HeaderBar/AudioVisualizer");
            if (viz != null)
            {
                for (int i = 0; i < viz.childCount; i++)
                    if (viz.GetChild(i) is RectTransform rt) _visualizerBars.Add(rt);
            }

            CreateTypewriterBlip();
        }

        private void CreateTypewriterBlip()
        {
            const int sampleRate = 22050;
            int samples = Mathf.RoundToInt(sampleRate * 0.025f);
            byte[] pcm = new byte[samples * 2];
            for (int i = 0; i < samples; i++)
            {
                float env = 1f - (float)i / samples;
                short s = (short)Mathf.RoundToInt(Mathf.Sin(2f * Mathf.PI * 1120f * i / sampleRate) * 0.12f * env * 32767f);
                pcm[i * 2] = (byte)(s & 0xFF);
                pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }

            var go = new GameObject("TypewriterAudio");
            go.transform.SetParent(transform, false);
            _typewriterAudioPlayer = go.AddComponent<AxAudioStreamPlayer>();
            _typewriterAudioPlayer.Stream = AxAudioStream.FromPcm16(pcm, sampleRate, stereo: false, "typewriter_blip");
            _typewriterAudioPlayer.VolumeDb = -16f;
            _typewriterAudioPlayer.Bus = "SFX";
        }

        /// <summary>The original-compatible alias matching <c>CyberDialogueBubble.SetDialogueLine</c>.</summary>
        public void SetDialogueLine(string rawText, string speakerName = "AXIOM-7 // TRANSMISSION ONLINE") =>
            ShowLine(speakerName, rawText);

        /// <summary>The original-compatible alias matching <c>CyberDialogueBubble.CompleteTyping</c>.</summary>
        public void CompleteTyping()
        {
            if (_isTyping) AdvanceOrSkip();
        }

        /// <summary>Starts transmitting a new dialogue line with typewriter reveal.</summary>
        public void ShowLine(string speaker, string bbcodeText, string channel = "ENCRYPTED // AXIOM-7")
        {
            if (_speakerLabel != null) _speakerLabel.text = speaker;
            if (_channelLabel != null) _channelLabel.text = channel;
            if (_advancePrompt != null) _advancePrompt.SetActive(false);

            if (_dialogueLabel != null)
            {
                _dialogueLabel.richText = true;
                _dialogueLabel.text = bbcodeText;
                _dialogueLabel.ForceMeshUpdate();
                _totalCharCount = _dialogueLabel.textInfo.characterCount;
                _currentCharIndex = 0;
                _dialogueLabel.maxVisibleCharacters = 0;
            }
            _isTyping = _totalCharCount > 0;
            _typewriterTimer = 0f;
            if (!_isTyping) FinishLine();
        }

        /// <summary>Completes the current line immediately or requests advancing to the next line.</summary>
        public void AdvanceOrSkip()
        {
            if (_isTyping)
            {
                _currentCharIndex = _totalCharCount;
                if (_dialogueLabel != null) _dialogueLabel.maxVisibleCharacters = int.MaxValue;
                FinishLine();
            }
            else
            {
                AdvanceRequested?.Invoke();
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;

            for (int i = 0; i < _visualizerBars.Count; i++)
            {
                float amp = _isTyping ? 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(_time * 14f + i * 0.9f)) : 0.2f;
                var sd = _visualizerBars[i].sizeDelta;
                _visualizerBars[i].sizeDelta = new Vector2(sd.x, 20f * amp);
            }

            if (!_isTyping || _dialogueLabel == null) return;
            _typewriterTimer += dt;
            while (_typewriterTimer >= TypewriterSpeed && _currentCharIndex < _totalCharCount)
            {
                _typewriterTimer -= TypewriterSpeed;
                _currentCharIndex++;
                _dialogueLabel.maxVisibleCharacters = _currentCharIndex;
                if (EnableTypingSound && _currentCharIndex % 2 == 0) _typewriterAudioPlayer?.Play();
            }
            if (_currentCharIndex >= _totalCharCount) FinishLine();
        }

        private void FinishLine()
        {
            _isTyping = false;
            if (_advancePrompt != null) _advancePrompt.SetActive(true);
            LineCompleted?.Invoke();
        }
    }
}
