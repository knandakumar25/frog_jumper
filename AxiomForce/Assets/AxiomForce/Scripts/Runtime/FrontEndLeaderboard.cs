#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using static AxiomForce.FrontEndSelectors;

namespace AxiomForce
{
    /// <summary>Renders anonymous campaign leaderboard results and releases the request when its screen is removed.</summary>
    public sealed class FrontEndLeaderboard : MonoBehaviour
    {
        /// <summary>An individual public score. The API's optional fields are not needed by this screen.</summary>
        internal readonly record struct Entry(long Rank, string Player, long Score);

        private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(10) };
        private readonly List<GameObject> _rows = new();
        private RectTransform? _table;
        private int _generation;
        private CancellationTokenSource? _request;

        /// <summary>Binds the authored scrolling table and reads the public endpoint unless a test supplied a response.</summary>
        internal void Bind(FrontEndScreen screen, Func<string?>? fixture = null)
        {
            _table = (RectTransform)screen.Node("VBoxContainer/ScrollContainer/ScoresTable");
            var back = Button(transform, "VBoxContainer/BackButton");
            screen.Back = () => Return(screen);
            back.onClick.AddListener(() => screen.Back?.Invoke());
            screen.Focus(back);
            if (fixture != null) RenderResponse(fixture());
            else if (AuthManager.Instance is { UsesPlatform: true } auth)
            {
                Render(Array.Empty<Entry>(), null);
                _ = ReadBoard(auth);
            }
            else if (AuthManager.Instance != null)
            {
                Render(Array.Empty<Entry>(), null);
                _ = ReadScores(AuthManager.Instance.ApiBaseUrl);
            }
            else RenderResponse(null);
        }

        /// <summary>Reads the public board without session headers and ignores responses for a replaced view.</summary>
        private async Task ReadScores(string apiBase)
        {
            int generation = ++_generation;
            using var request = new CancellationTokenSource();
            _request = request;
            string? response = null;
            try
            {
                using var message = await Client.GetAsync(apiBase.TrimEnd('/') + "/game/leaderboard/", request.Token);
                if (message.IsSuccessStatusCode) response = await message.Content.ReadAsStringAsync();
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or UriFormatException or InvalidOperationException)
            {
                // Transport failures land in the same unavailable state as a non-200 result.
            }
            finally
            {
                if (_request == request) _request = null;
            }
            if (this == null || !isActiveAndEnabled || generation != _generation) return;
            RenderResponse(response);
        }

        /// <summary>Reads Epic's board, which needs a signed-in player, and ignores answers for a replaced view.</summary>
        private async Task ReadBoard(AuthManager auth)
        {
            int generation = ++_generation;
            var entries = await auth.QueryBoardAsync();
            if (this == null || !isActiveAndEnabled || generation != _generation) return;
            RenderEntries(entries);
        }

        /// <summary>Interprets the valid empty, populated and unavailable cases without echoing untrusted text as markup.</summary>
        private void RenderResponse(string? response) => RenderEntries(Parse(response));

        /// <summary>Shows the rows, "no scores yet", or unavailable for null.</summary>
        private void RenderEntries(IReadOnlyList<Entry>? entries)
        {
            if (entries == null)
                Render(Array.Empty<Entry>(), ("Leaderboard unavailable", "-"));
            else
                Render(entries, entries.Count == 0 ? ("No scores yet", "0") : null);
        }

        /// <summary>Reads an ordered public score array, ignoring malformed rows and unused identity fields.</summary>
        internal static IReadOnlyList<Entry>? Parse(string? response)
        {
            if (response == null) return null;
            try
            {
                using var json = JsonDocument.Parse(response);
                if (json.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<Entry>();
                var entries = new List<Entry>();
                foreach (var element in json.RootElement.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object) continue;
                    string player = element.TryGetProperty("username", out var value) && value.ValueKind == JsonValueKind.String
                        ? value.GetString() ?? "?" : "?";
                    entries.Add(new Entry(Number(element, "rank"), player, Number(element, "score")));
                }
                return entries;
            }
            catch (JsonException)
            {
                return Array.Empty<Entry>();
            }
        }

        /// <summary>Reads a numeric endpoint field with the same zero fallback as the reference.</summary>
        private static long Number(JsonElement element, string name) =>
            element.TryGetProperty(name, out var number) && number.ValueKind == JsonValueKind.Number &&
            number.TryGetInt64(out long value) ? value : 0;

        /// <summary>Replaces all rows at once so refreshes never duplicate the header or prior results.</summary>
        private void Render(IReadOnlyList<Entry> entries, (string Label, string Value)? status)
        {
            if (_table == null) return;
            foreach (var row in _rows)
            {
                row.SetActive(false);
                Destroy(row);
            }
            _rows.Clear();
            AddRow(Text("Player"), Text("Best Score"), true);
            foreach (var entry in entries)
                AddRow($"{entry.Rank}. {entry.Player}", entry.Score.ToString(CultureInfo.InvariantCulture), false);
            if (status is { } message) AddRow(Text(message.Label), message.Value, false);
            LayoutRebuilder.MarkLayoutForRebuild(_table);
        }

        /// <summary>Builds a 40-pixel row with the same 300-pixel column minimums as the original board.</summary>
        private void AddRow(string player, string score, bool header)
        {
            if (_table == null) return;
            var row = new GameObject(header ? "HeaderRow" : $"ScoreRow{_rows.Count}", typeof(RectTransform));
            row.transform.SetParent(_table, false);
            var layout = row.AddComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = 40;
            float first = AddColumn("Player", player, 0);
            float second = AddColumn("Score", score, first + 4);
            layout.minWidth = layout.preferredWidth = first + 4 + second;
            _rows.Add(row);

            // Width grows with the literal label to preserve horizontal scrolling for long usernames.
            float AddColumn(string name, string content, float left)
            {
                var label = MakeLabel(row.transform, name, header ? 24 : 22);
                label.text = content;
                float width = Mathf.Max(300, Mathf.Ceil(label.preferredWidth));
                TopRect(label.rectTransform, Vector2.zero, Vector2.up, new Vector2(left, 0), new Vector2(left + width, 0));
                label.color = header ? new Color(0, .94f, 1) : new Color(.88f, .92f, 1);
                return width;
            }
        }

        /// <summary>Cancels a pending response and invalidates completions in the same frame.</summary>
        private void Cancel()
        {
            _generation++;
            _request?.Cancel();
            _request = null;
        }

        /// <summary>Prevents a request from rendering on an inactive or destroyed view.</summary>
        private void OnDisable() => Cancel();
    }
}
