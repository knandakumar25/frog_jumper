#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Shared <see cref="CutsceneOverlayBase"/> for cutscenes whose subtitle timeline is driven by
    /// <c>cues.json</c> under <see cref="CutsceneOverlayBase.ArtPath"/>.
    /// </summary>
    public abstract class CueDrivenCutsceneOverlayBase : CutsceneOverlayBase
    {
        private readonly List<(double Start, double End, string Line)> _cues = new();
        private bool _cuesLoaded;

        protected override void ApplyTimeline(double seconds)
        {
            if (!_cuesLoaded)
            {
                _cuesLoaded = true;
                string path = CampaignArtworkRules.CuesPath(ArtPath);
                string? json = GodotRes.Exists(path) ? GodotRes.LoadText(path) : null;
                if (!string.IsNullOrEmpty(json))
                {
                    using var doc = JsonDocument.Parse(json);
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        double start = el.TryGetProperty("start", out var s) ? s.GetDouble() : 0.0;
                        double end = el.TryGetProperty("end", out var e) ? e.GetDouble() : 0.0;
                        string speaker = el.TryGetProperty("speaker", out var sp) ? sp.GetString() ?? "" : "";
                        string text = el.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "";
                        string line = string.IsNullOrEmpty(speaker) ? text : $"{speaker}: {text}";
                        _cues.Add((start, end, line));
                    }
                }
            }

            string current = "";
            for (int i = 0; i < _cues.Count; i++)
            {
                if (seconds >= _cues[i].Start && seconds < _cues[i].End)
                {
                    current = _cues[i].Line;
                    break;
                }
            }

            if (SubtitleLabel != null) SubtitleLabel.text = current;
            if (SubtitlePanelImage != null) SubtitlePanelImage.enabled = !string.IsNullOrEmpty(current);
        }
    }
}
