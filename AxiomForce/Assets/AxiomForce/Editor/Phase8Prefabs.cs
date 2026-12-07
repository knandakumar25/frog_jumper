using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static AxiomForce.Editor.GodotControlDocument;
using Object = UnityEngine.Object;

namespace AxiomForce.Editor
{
    /// <summary>Converts the authored Phase 8 reference scene trees into reusable uGUI prefabs.</summary>
    public static class Phase8Prefabs
    {
        internal const string Output = "Assets/AxiomForce/Resources/FrontEnd";
        private const string Main = "res://scenes/main_menu/";
        private const string DefaultFont = "res://assets/fonts/NotoSans-Regular.ttf";
        private const string Orbitron = "res://assets/fonts/Orbitron-VariableFont.ttf";
        private const string Rajdhani = "res://assets/fonts/Rajdhani-Bold.ttf";
        private static readonly string[] Screens =
        {
            Main + "game_home.tscn", Main + "main_menu.tscn", Main + "level_selection.tscn",
            Main + "operative_upgrade_screen.tscn", Main + "character_selection.tscn", Main + "leaderboard.tscn",
            Main + "loading_screen.tscn", Main + "deployment_cutscene.tscn", Main + "falling_character.tscn",
            Main + "story_intro.tscn", "res://scenes/gameplay/pause_menu.tscn"
        };

        /// <summary>Rebuilds the prefab resources from the sibling Godot reference using the current Editor.</summary>
        [MenuItem("Axiom Force/Phase 8/Convert Godot menus")]
        public static void Apply()
        {
            string project = Path.GetDirectoryName(Application.dataPath);
            string reference = Path.GetFullPath(Path.Combine(project, "..", "reference", "godot"));
            if (!File.Exists(Path.Combine(reference, "project.godot")))
                throw new DirectoryNotFoundException($"Godot reference project not found at {reference}.");
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder("Assets/AxiomForce/Resources", "FrontEnd");

            var converter = new Converter(reference);
            foreach (string screen in Screens)
            {
                GameObject root = converter.Build(screen);
                try
                {
                    string path = $"{Output}/{Path.GetFileNameWithoutExtension(screen)}.prefab";
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                    if (!saved) throw new IOException($"Unity did not save {path}.");
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        /// <summary>Loads each scene and inherited theme once during a conversion pass.</summary>
        internal sealed class Converter
        {
            private readonly string _reference;
            private readonly Dictionary<string, GodotControlDocument> _documents = new(StringComparer.Ordinal);
            private readonly HashSet<string> _building = new(StringComparer.Ordinal);

            /// <summary>Uses the specified Godot project as the root of all res:// declarations.</summary>
            internal Converter(string reference) => _reference = Path.GetFullPath(reference);

            /// <summary>Builds a temporary scene hierarchy. The caller owns the returned object.</summary>
            internal GameObject Build(string screen, GodotControlDocument inheritedTheme = null)
            {
                if (!_building.Add(screen)) throw new InvalidDataException($"Circular PackedScene instance in {screen}.");
                GameObject root = null;
                try
                {
                    var parents = new Dictionary<string, (RectTransform rect, GodotControlDocument theme)>(StringComparer.Ordinal);
                    var drawOrder = new Dictionary<RectTransform, int>();
                    GodotControlDocument document = Load(screen);
                    foreach (var node in document.Nodes)
                    {
                        string name = node.Attribute("name");
                        string parentPath = node.Attribute("parent");
                        var (parent, parentTheme) = parentPath.Length == 0 ? (null, inheritedTheme) : parents[parentPath];
                        string path = parent == null ? "." : parentPath == "." ? name : $"{parentPath}/{name}";
                        string themePath = document.PathOf(node.Values.GetValueOrDefault("theme", ""));
                        var theme = themePath.Length == 0 ? parentTheme : Load(themePath);
                        string packed = document.PathOf(node.Attribute("instance"));
                        RectTransform rect;
                        if (packed.Length != 0)
                        {
                            rect = (RectTransform)Build(packed, theme).transform;
                            rect.name = name;
                            rect.SetParent(parent, false);
                            // The nested scene supplies root layout unless the instancing node overrides it.
                            if (node.Values.ContainsKey("anchor_right") || node.Values.ContainsKey("offset_right"))
                                SetRect(rect, node.Values);
                            if (node.Values.TryGetValue("visible", out string shown)) rect.gameObject.SetActive(shown != "false");
                            var instanced = rect.GetComponent<GodotControlLayout>();
                            instanced.SourceIdentity = $"{screen}::{path}|{packed}::.";
                            // Godot applies the instancing node's own properties over the nested root's, so the
                            // container sizing keys written on the instance win (story_intro's dialogue bubble sets
                            // 540x360, expand-fill across and shrink-centre down over the bubble scene's 580x360).
                            if (node.Values.ContainsKey("custom_minimum_size"))
                                instanced.MinimumSize = Vector(node.Values, "custom_minimum_size");
                            if (node.Values.ContainsKey("size_flags_horizontal"))
                                instanced.SizeFlags.x = Int(node.Values, "size_flags_horizontal", 1);
                            if (node.Values.ContainsKey("size_flags_vertical"))
                                instanced.SizeFlags.y = Int(node.Values, "size_flags_vertical", 1);
                            if (node.Values.ContainsKey("size_flags_stretch_ratio"))
                                instanced.StretchRatio = Mathf.Max(0.00001f, Number(node.Values, "size_flags_stretch_ratio", 1f));
                        }
                        else
                        {
                            rect = NewRect(name, parent);
                            if (parent == null) root = rect.gameObject;
                            Configure(rect, node.Attribute("type"), node.Values, document, theme, $"{screen}::{path}");
                        }
                        parents.Add(path, (rect, theme));
                        drawOrder.Add(rect, Int(node.Values, "z_index"));
                    }
                    if (root == null) throw new InvalidDataException($"No scene root in {screen}.");
                    ConnectScrollViews(parents);
                    SortDrawOrder(drawOrder);
                    if (screen == Main + "main_menu.tscn") ApplyMainMenuStyles(root.transform);
                    return root;
                }
                catch
                {
                    if (root != null) Object.DestroyImmediate(root);
                    throw;
                }
                finally { _building.Remove(screen); }
            }

            /// <summary>Resolves and caches a source document beneath the selected Godot root.</summary>
            private GodotControlDocument Load(string resource)
            {
                if (_documents.TryGetValue(resource, out var cached)) return cached;
                if (!resource.StartsWith(GodotRes.Prefix, StringComparison.Ordinal))
                    throw new InvalidDataException($"Expected a Godot resource path: {resource}.");
                string path = Path.GetFullPath(Path.Combine(_reference, resource.Substring(GodotRes.Prefix.Length)));
                if (!path.StartsWith(_reference + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Reference path leaves the Godot project: {resource}.");
                var document = Read(path);
                _documents.Add(resource, document);
                return document;
            }
        }

        /// <summary>Bakes the runtime theme overrides from Godot's MenuSettingsManager into its menu prefab.</summary>
        private static void ApplyMainMenuStyles(Transform root)
        {
            const string settings = "SettingsPopup/VBoxContainer/";
            const string audio = settings + "AudioOptions/VBoxContainer/";
            const string records = "ContinuePopup/VBoxContainer/";
            const string confirm = "ConfirmPopup/VBoxContainer/";
            const string campaign = "NewGamePopup/VBoxContainer/";
            var cyan = new Color(0, .94f, 1, .85f);
            var pink = new Color(1, 0, .5f);
            var headline = new Color(0, .94f, 1, .95f);
            var ink = new Color(.95f, .98f, 1);
            foreach (string name in new[] { "SettingsPopup", "KeybindingsPopup", "ContinuePopup", "ConfirmPopup", "NewGamePopup" })
            {
                if (root.Find(name)?.GetComponent<GodotControlStyle>() is not { } panel) continue;
                panel.Normal = new GodotControlStyle.Skin
                {
                    Background = new Color(.04f, .08f, .18f, .95f), Stroke = cyan,
                    Radius = Vector4.one * 12, Border = Vector4.one * 2, Insets = Vector4.one * 24
                };
            }
            Label(settings + "Title", Orbitron, 24, headline, "// SYSTEM CALIBRATION //");
            Label("KeybindingsPopup/VBoxContainer/Title", Orbitron, 24, headline, "// CUSTOM CONTROLS REBIND //");
            Label(records + "Title", Orbitron, 24, headline, "// OPERATIVE RECORDS MATRIX //");
            Label(campaign + "Message", Orbitron, 24, headline);
            Label(confirm + "ConfirmLabel", Rajdhani, 22, ink);
            foreach (string name in new[] { "VolumeLabel", "LanguageLabel", "DisplayLabel" })
                Label(audio + name, Orbitron, 16, new Color(.9f, .95f, 1, .9f));
            StyleButton(audio + "ControlsButton", cyan, "// REBIND CONTROLS");
            StyleButton(settings + "ButtonContainer/ApplyButton", cyan, "Apply");
            StyleButton(settings + "ButtonContainer/CloseButton", pink, "Close");
            StyleButton(records + "BackButton", cyan, "Back");
            StyleButton(confirm + "ButtonContainer/YesButton", pink);
            StyleButton(confirm + "ButtonContainer/NoButton", cyan);
            StyleButton(campaign + "ButtonContainer/ConfirmButton", cyan);
            StyleButton(campaign + "ButtonContainer/CancelButton", pink);
            StyleSlider(audio + "MasterSlider");

            // The converted captions still go through MainMenu's normal locale refresh.
            void Label(string path, string font, int size, Color color, string text = null)
            {
                if (root.Find(path)?.GetComponent<TMP_Text>() is not { } label) return;
                label.font = GodotRes.LoadTmpFont(font);
                label.fontSize = size;
                label.color = color;
                if (text != null) label.text = text;
            }

            // Godot uses the hovered button skin for presses and a separate native focus border.
            void StyleButton(string path, Color border, string text = null)
            {
                if (root.Find(path)?.GetComponent<GodotControlStyle>() is not { } style) return;
                style.Normal = new GodotControlStyle.Skin
                {
                    Background = new Color(.06f, .10f, .22f, .90f), Stroke = border,
                    Radius = Vector4.one * 8, Border = Vector4.one * 2, Insets = Vector4.one * 2
                };
                style.Hover = style.Pressed = new GodotControlStyle.Skin
                {
                    Background = new Color(.12f, .18f, .38f, .98f), Stroke = pink,
                    Radius = Vector4.one * 8, Border = Vector4.one * 2, Insets = Vector4.one * 2
                };
                style.CaptionColors[0] = ink;
                Label(path + "/__Caption", Orbitron, 18, ink, text);
                Stretch(style.Caption.rectTransform, style.Normal.Insets);
            }

            // MenuSettingsManager.StyleCyberSlider. Godot's HSlider is as tall as its grabber icon (28) and draws the
            // track and the highlighted area at the slider style's minimum height (content margins 6 + 6 = 12),
            // centered. The grabber moves over the width less its own 20 pixels, and the highlight ends at the
            // grabber's center. Fill and grabber therefore move into areas inset 10 pixels on each side, and the fill
            // reaches back to the slider's left edge.
            void StyleSlider(string path)
            {
                var rect = root.Find(path) as RectTransform;
                if (rect == null || !rect.TryGetComponent<Slider>(out var slider)) return;
                const float trackInset = (CyberSliderGrabber.Height - 12) / 2f;
                const float half = CyberSliderGrabber.Width / 2f;
                rect.GetComponent<GodotControlLayout>().MinimumSize.y = CyberSliderGrabber.Height;
                var track = rect.GetComponent<GodotControlStyle>();
                track.Normal = new GodotControlStyle.Skin
                {
                    Background = new Color(.04f, .08f, .18f, .95f), Stroke = new Color(0, .94f, 1, .65f),
                    Border = Vector4.one * 2, Radius = Vector4.one * 4, Expand = new Vector4(0, -trackInset, 0, -trackInset)
                };
                track.Hover = track.Pressed = track.Disabled = track.Normal;

                var fillArea = NewRect("__FillArea", rect);
                Stretch(fillArea, new Vector4(half, 0, half, 0));
                fillArea.SetSiblingIndex(0);
                var fill = (RectTransform)slider.fillRect;
                fill.SetParent(fillArea, false);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = Vector2.one;
                fill.offsetMin = new Vector2(-half, 0);
                fill.offsetMax = Vector2.zero;
                var highlight = fill.GetComponent<GodotControlStyle>();
                highlight.Normal = new GodotControlStyle.Skin
                {
                    Background = new Color(0, .85f, 1, .9f), Stroke = new Color(1, 0, .5f, 1),
                    Border = Vector4.one, Radius = Vector4.one * 4, Expand = new Vector4(0, -trackInset, 0, -trackInset)
                };
                highlight.Hover = highlight.Pressed = highlight.Disabled = highlight.Normal;

                var handleArea = NewRect("__HandleArea", rect);
                Stretch(handleArea, new Vector4(half, 0, half, 0));
                var handle = (RectTransform)slider.handleRect;
                handle.SetParent(handleArea, false);
                handle.anchorMin = handle.anchorMax = new Vector2(0, .5f);
                // uGUI Slider stretches the handle over its area vertically (anchors y 0..1); the 28-pixel area is the height.
                handle.sizeDelta = new Vector2(CyberSliderGrabber.Width, 0);
                Object.DestroyImmediate(handle.GetComponent<Image>());
                handle.gameObject.AddComponent<RawImage>().raycastTarget = false;
                handle.gameObject.AddComponent<CyberSliderGrabber>();
                slider.fillRect = fill;
                slider.handleRect = handle;
            }
        }

        /// <summary>Copies static visual and layout properties. Runtime screen controllers own script behavior.</summary>
        private static void Configure(RectTransform rect, string type, Dictionary<string, string> values,
            GodotControlDocument document, GodotControlDocument theme, string identity)
        {
            GameObject node = rect.gameObject;
            bool containerChild = rect.parent != null && rect.parent.TryGetComponent<GodotControlContainer>(out _);
            SetRect(rect, values);
            if (values.GetValueOrDefault("clip_contents") == "true") node.AddComponent<RectMask2D>();
            var layout = node.AddComponent<GodotControlLayout>();
            layout.SourceIdentity = identity;
            layout.MinimumSize = Vector(values, "custom_minimum_size");
            layout.SizeFlags = new Vector2Int(Int(values, "size_flags_horizontal", 1), Int(values, "size_flags_vertical", 1));
            layout.StretchRatio = Mathf.Max(0.00001f, Number(values, "size_flags_stretch_ratio", 1f));
            layout.Grow = new Vector2Int(Int(values, "grow_horizontal", 1), Int(values, "grow_vertical", 1));
            layout.OriginalMinOffset = rect.offsetMin;
            layout.OriginalMaxOffset = rect.offsetMax;
            layout.Anchored = rect.parent != null && !containerChild;

            string script = document.PathOf(values.GetValueOrDefault("script", ""));
            if (script.EndsWith("/CyberButton.cs", StringComparison.Ordinal)) type = "CyberButton";
            if (script.EndsWith("/CyberDropdown.cs", StringComparison.Ordinal)) type = "CyberDropdown";

            switch (type)
            {
                case "Label":
                case "RichTextLabel":
                    layout.Wrap = Int(values, "autowrap_mode") != 0 || type == "RichTextLabel";
                    layout.Caption = AddText(rect, type, values, document, theme, layout);
                    break;
                case "Button":
                case "CyberButton":
                    AddButton(rect, values, document, theme, layout, type == "CyberButton");
                    break;
                case "CyberDropdown":
                    AddDropdown(rect, layout);
                    break;
                case "TextureRect":
                    var texture = node.AddComponent<GodotControlTexture>();
                    texture.texture = LoadTexture(values, document);
                    texture.Stretch = (GodotStretchMode)Int(values, "stretch_mode");
                    texture.Expand = (GodotExpandMode)Int(values, "expand_mode");
                    texture.FlipHorizontal = values.GetValueOrDefault("flip_h") == "true";
                    texture.FlipVertical = values.GetValueOrDefault("flip_v") == "true";
                    texture.raycastTarget = false;
                    break;
                case "NinePatchRect":
                    var patch = node.AddComponent<GodotControlStyle>();
                    patch.Normal = new GodotControlStyle.Skin
                    {
                        Texture = LoadTexture(values, document),
                        Insets = Edges(values, "patch_margin_")
                    };
                    patch.raycastTarget = false;
                    break;
                case "ColorRect":
                    var fill = node.AddComponent<Image>();
                    fill.color = Tint(values, "color", Color.white);
                    fill.raycastTarget = Int(values, "mouse_filter") != 2;
                    break;
                case "Panel":
                case "PanelContainer":
                    var panel = node.AddComponent<GodotControlStyle>();
                    panel.Normal = ReadStyle(type, "panel", values, document, theme, DefaultPanel);
                    panel.raycastTarget = Int(values, "mouse_filter") != 2;
                    if (type == "PanelContainer")
                        AddContainer(node, GodotControlContainer.Kind.Margin, type, values, theme).padding = Padding(panel.Normal.Insets);
                    break;
                case "VBoxContainer": AddContainer(node, GodotControlContainer.Kind.Vertical, type, values, theme); break;
                case "HBoxContainer": AddContainer(node, GodotControlContainer.Kind.Horizontal, type, values, theme); break;
                case "MarginContainer": AddContainer(node, GodotControlContainer.Kind.Margin, type, values, theme); break;
                case "GridContainer": AddContainer(node, GodotControlContainer.Kind.Grid, type, values, theme); break;
                case "CenterContainer": AddContainer(node, GodotControlContainer.Kind.Center, type, values, theme); break;
                case "AspectRatioContainer": AddContainer(node, GodotControlContainer.Kind.Aspect, type, values, theme); break;
                case "ScrollContainer":
                    if (!node.TryGetComponent<RectMask2D>(out _)) node.AddComponent<RectMask2D>();
                    var scroll = node.AddComponent<ScrollRect>();
                    scroll.viewport = rect;
                    scroll.movementType = ScrollRect.MovementType.Clamped;
                    scroll.horizontal = Int(values, "horizontal_scroll_mode", 1) != 0;
                    scroll.vertical = Int(values, "vertical_scroll_mode", 1) != 0;
                    var scrolling = AddContainer(node, GodotControlContainer.Kind.Scroll, type, values, theme);
                    scrolling.ScrollAxes = new Vector2Int(scroll.horizontal ? 1 : 0, scroll.vertical ? 1 : 0);
                    var target = node.AddComponent<Image>();
                    target.color = Color.clear;
                    break;
                case "HSlider":
                case "ProgressBar":
                    AddSlider(rect, type, values, document, theme, layout);
                    break;
                case "SubViewport":
                    // The deployment behavior owns the reference-sized stage and viewport render path.
                    layout.Anchored = false;
                    Stretch(rect);
                    break;
                case "SubViewportContainer":
                case "Control":
                    break;
                default:
                    // Stage sprites, cameras, animations, environment and audio retain stable anchors for their screen owner.
                    node.AddComponent<LayoutElement>().ignoreLayout = true;
                    layout.Anchored = false;
                    break;
            }
            var tint = Tint(values, "self_modulate", Color.white);
            var graphic = node.GetComponent<Graphic>();
            if (graphic != null) graphic.color *= tint;
            if (values.ContainsKey("modulate"))
            {
                var modulation = Tint(values, "modulate", Color.white);
                node.AddComponent<CanvasGroup>().alpha = modulation.a;
                if (graphic != null) graphic.color *= new Color(modulation.r, modulation.g, modulation.b, 1);
            }
            node.SetActive(values.GetValueOrDefault("visible") != "false");
        }

        /// <summary>Creates geometry data for the specific Godot container.</summary>
        private static GodotControlContainer AddContainer(GameObject node, GodotControlContainer.Kind kind, string type,
            Dictionary<string, string> values, GodotControlDocument theme)
        {
            var container = node.AddComponent<GodotControlContainer>();
            container.Arrangement = kind;
            int separation = Constant(type, "separation", values, theme, 4);
            container.HorizontalGap = Constant(type, "h_separation", values, theme, separation);
            container.VerticalGap = Constant(type, "v_separation", values, theme, separation);
            container.Alignment = Int(values, "alignment");
            container.Columns = Int(values, "columns", 1);
            container.AspectRatio = Mathf.Max(.00001f, Number(values, "ratio", 1));
            container.AspectStretch = Int(values, "stretch_mode", 2);
            container.AspectAlignment = new Vector2(Int(values, "alignment_horizontal", 1), Int(values, "alignment_vertical", 1)) / 2;
            if (kind == GodotControlContainer.Kind.Margin)
                container.padding = Padding(new Vector4(Constant(type, "margin_left", values, theme, 0),
                    Constant(type, "margin_top", values, theme, 0), Constant(type, "margin_right", values, theme, 0),
                    Constant(type, "margin_bottom", values, theme, 0)));
            return container;
        }

        /// <summary>Assigns ScrollRect content without wrapping the authored path in a synthetic viewport.</summary>
        private static void ConnectScrollViews(Dictionary<string, (RectTransform rect, GodotControlDocument theme)> nodes)
        {
            foreach (var (rect, _) in nodes.Values)
            {
                if (!rect.TryGetComponent<ScrollRect>(out var scroll)) continue;
                foreach (Transform child in rect)
                {
                    if (child is RectTransform content)
                    {
                        scroll.content = content;
                        break;
                    }
                }
            }
        }

        /// <summary>Applies the authored Z order to free siblings while preserving the reference's equal-Z paint order.</summary>
        private static void SortDrawOrder(Dictionary<RectTransform, int> drawOrder)
        {
            foreach (Transform parent in drawOrder.Where(entry => entry.Value != 0).Select(entry => entry.Key.parent).Distinct())
            {
                if (parent == null || parent.GetComponent<GodotControlContainer>() != null) continue;
                var ordered = parent.OfType<RectTransform>().OrderBy(child => drawOrder.GetValueOrDefault(child)).ToArray();
                for (int i = 0; i < ordered.Length; i++) ordered[i].SetSiblingIndex(i);
            }
        }

        /// <summary>Uses Godot's default top-left anchors and maps opposite Y edges into Unity.</summary>
        private static void SetRect(RectTransform rect, Dictionary<string, string> values)
        {
            rect.pivot = new Vector2(0, 1);
            rect.anchorMin = new Vector2(Number(values, "anchor_left"), 1 - Number(values, "anchor_bottom"));
            rect.anchorMax = new Vector2(Number(values, "anchor_right"), 1 - Number(values, "anchor_top"));
            rect.offsetMin = new Vector2(Number(values, "offset_left"), -Number(values, "offset_bottom"));
            rect.offsetMax = new Vector2(Number(values, "offset_right"), -Number(values, "offset_top"));
            if (values.ContainsKey("position") && !values.ContainsKey("offset_left"))
            {
                var position = Vector(values, "position");
                rect.anchoredPosition = new Vector2(position.x, -position.y);
            }
            var scale = Vector(values, "scale", Vector2.one);
            rect.localScale = new Vector3(scale.x, scale.y, 1);
            rect.localEulerAngles = new Vector3(0, 0, -Number(values, "rotation") * Mathf.Rad2Deg);
        }

        /// <summary>Creates an authored or generated rectangle under the specified parent.</summary>
        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.pivot = new Vector2(0, 1);
            return rect;
        }

        /// <summary>Fits a generated child to its parent with Godot-order insets.</summary>
        private static void Stretch(RectTransform rect, Vector4 insets = default)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(insets.x, insets.w);
            rect.offsetMax = new Vector2(-insets.z, -insets.y);
        }

        /// <summary>Copies the text, alignment, font resource and font-size overrides for a label.</summary>
        private static TextMeshProUGUI AddText(RectTransform rect, string type, Dictionary<string, string> values,
            GodotControlDocument document, GodotControlDocument theme, GodotControlLayout layout)
        {
            string font = document.PathOf(values.GetValueOrDefault("theme_override_fonts/font", ""));
            if (font.Length == 0) font = document.PathOf(values.GetValueOrDefault("theme_override_fonts/normal_font", ""));
            if (font.Length == 0 && theme != null)
                font = theme.PathOf(theme.Properties.GetValueOrDefault($"{type}/fonts/font",
                    theme.Properties.GetValueOrDefault("default_font", "")));
            int size = Int(values, "theme_override_font_sizes/font_size",
                Int(values, "theme_override_font_sizes/normal_font_size",
                    theme == null ? 16 : Int(theme.Properties, $"{type}/font_sizes/font_size",
                        Int(theme.Properties, "default_font_size", 16))));
            Color tint = ThemeColor(type, "font_color", values, theme, Color.white);
            int horizontal = Int(values, "horizontal_alignment", type == "Button" ? 1 : 0);
            int vertical = Int(values, "vertical_alignment", type == "Button" ? 1 : 0);
            var text = Text(rect, Decode(values.GetValueOrDefault("text", "")), font, size, tint,
                (TextAlignmentOptions)((1 << Mathf.Clamp(horizontal, 0, 3)) | (1 << (8 + Mathf.Clamp(vertical, 0, 2)))));
            text.richText = type == "RichTextLabel";
            text.textWrappingMode = layout.Wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            int outlineSize = Int(values, "theme_override_constants/outline_size");
            if (outlineSize > 0)
            {
                layout.OutlineCaption = text;
                layout.OutlineSize = outlineSize;
                layout.OutlineColor = ThemeColor(type, "font_outline_color", values, theme, Color.black);
            }
            return text;
        }

        /// <summary>Creates a non-interactive caption backed by an existing imported Godot font.</summary>
        private static TextMeshProUGUI Text(RectTransform rect, string value, string font, int size, Color color,
            TextAlignmentOptions alignment)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font == "res://assets/fonts/LocaleSelectorFont.tres"
                ? Resources.Load<TMP_FontAsset>(GodotRes.ToResourcesPath(font) + " SDF")
                : GodotRes.LoadTmpFont(font) ?? GodotRes.LoadTmpFont(DefaultFont);
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.richText = false;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static readonly GodotControlStyle.Skin DefaultPanel = new()
        {
            Background = new Color(.1f, .1f, .1f, .6f), Radius = Vector4.one * 3
        };
        private static readonly GodotControlStyle.Skin DefaultButton = new()
        {
            Background = new Color(.1f, .1f, .1f, .6f), Insets = Vector4.one * 4, Radius = Vector4.one * 3
        };
        private static readonly GodotControlStyle.Skin DefaultFocus = new()
        {
            Stroke = new Color(1, 1, 1, .75f), Border = Vector4.one * 2,
            Radius = Vector4.one * 3, Expand = Vector4.one * 2
        };

        /// <summary>Maps Button and CyberButton controls to the same uGUI activation API.</summary>
        private static void AddButton(RectTransform rect, Dictionary<string, string> values, GodotControlDocument document,
            GodotControlDocument theme, GodotControlLayout layout, bool cyber)
        {
            var image = rect.gameObject.AddComponent<GodotControlStyle>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.interactable = values.GetValueOrDefault("disabled") != "true" &&
                values.GetValueOrDefault("IsDisabled") != "true";
            if (cyber)
            {
                rect.pivot = new Vector2(.5f, .5f);
                image.Normal = CyberSkin("normal");
                image.Hover = CyberSkin("hover");
                image.Pressed = CyberSkin("pressed");
                image.Disabled = image.Normal;
                var ink = new Color(.62f, .7f, .78f);
                var hoverInk = new Color(.85f, .9f, .95f);
                image.CaptionColors = new[] { ink, hoverInk, hoverInk, ink };
                var caption = NewRect("__Caption", rect);
                Stretch(caption, new Vector4(72, 12, 38, 28));
                image.Caption = Text(caption, Decode(values.GetValueOrDefault("MainText", "DEPLOY MISSION")), Rajdhani,
                    22, ink, TextAlignmentOptions.TopLeft);
                var index = NewRect("__Index", rect);
                Stretch(index, new Vector4(28, 22, 0, 0));
                image.IndexCaption = Text(index, Decode(values.GetValueOrDefault("IndexText", "01")), Orbitron,
                    15, new Color(0, .52f, .65f), TextAlignmentOptions.TopLeft);
                var sub = NewRect("__SubText", rect);
                Stretch(sub, new Vector4(72, 38, 38, 10));
                var subText = Text(sub, Decode(values.GetValueOrDefault("SubText", "// SECTOR ACCESS")), Rajdhani,
                    13, new Color(0, .48f, .60f, .9f), TextAlignmentOptions.TopLeft);
                // CyberButton.Setup2DLabelOverlay gives each label a black outline (title 5, subtitle 3, index 4).
                Outline(image.Caption, 5);
                Outline(subText, 3);
                Outline(image.IndexCaption, 4);
                layout.MinimumSize = Vector2.Max(layout.MinimumSize, new Vector2(240, 68));
                layout.SizeFlags.x = 3;
                return;
            }

            image.Normal = ReadStyle("Button", "normal", values, document, theme, DefaultButton);
            var hover = DefaultButton;
            hover.Background = new Color(.225f, .225f, .225f, .6f);
            image.Hover = ReadStyle("Button", "hover", values, document, theme, hover);
            var pressed = DefaultButton;
            pressed.Background = new Color(0, 0, 0, .6f);
            image.Pressed = ReadStyle("Button", "pressed", values, document, theme, pressed);
            var disabled = DefaultButton;
            disabled.Background = new Color(.1f, .1f, .1f, .3f);
            image.Disabled = ReadStyle("Button", "disabled", values, document, theme, disabled);
            image.Focus = ReadStyle("Button", "focus", values, document, theme, DefaultFocus);
            var text = NewRect("__Caption", rect);
            Stretch(text, image.Normal.Insets);
            layout.Caption = image.Caption = AddText(text, "Button", values, document, theme, layout);
            layout.CaptionInsets = new Vector2(image.Normal.Insets.x + image.Normal.Insets.z,
                image.Normal.Insets.y + image.Normal.Insets.w);
            image.CaptionColors = new[]
            {
                image.Caption.color,
                ThemeColor("Button", "font_hover_color", values, theme, Color.white),
                ThemeColor("Button", "font_pressed_color", values, theme, Color.white),
                ThemeColor("Button", "font_disabled_color", values, theme, new Color(.875f, .875f, .875f, .5f)),
                ThemeColor("Button", "font_focus_color", values, theme, new Color(.95f, .95f, .95f))
            };
        }

        /// <summary>
        /// Gives a code-built Godot label its black <c>outline_size</c> outline through the same runtime SDF outline
        /// that converted Labels use (<see cref="GodotControlLayout.OutlineCaption"/>).
        /// </summary>
        private static void Outline(TMP_Text caption, int size)
        {
            if (caption == null) return;
            // Unity's overloaded null check, not ??, decides whether the caption already has a layout.
            var layout = caption.gameObject.GetComponent<GodotControlLayout>();
            if (layout == null)
            {
                layout = caption.gameObject.AddComponent<GodotControlLayout>();
                // A code-made CyberButton label has no Godot node of its own: name it after its owning node, so
                // every identity in the prefab stays unique and still points at the authored button.
                var owner = caption.transform.parent != null
                    ? caption.transform.parent.GetComponentInParent<GodotControlLayout>(true) : null;
                layout.SourceIdentity = $"{(owner != null ? owner.SourceIdentity : "")}#{caption.name}";
            }
            layout.OutlineCaption = caption;
            layout.OutlineSize = size;
            layout.OutlineColor = Color.black;
        }

        /// <summary>Uses the shipped nine-patch layer for each CyberButton state.</summary>
        private static GodotControlStyle.Skin CyberSkin(string state) => new()
        {
            Texture = GodotRes.Load<Texture2D>($"res://assets/images/cyber_button_{state}.png"),
            Insets = new Vector4(70, 16, 70, 16)
        };

        /// <summary>
        /// Builds a uGUI dropdown with the look of Godot's <c>CyberDropdown</c> and an inactive list template laid out
        /// like its popup (frog_jumper/scripts/ui/CyberDropdown.cs).
        /// </summary>
        /// <remarks>
        /// <para>The closed body is a <see cref="CyberDropdownBody"/> (chamfered octagon, state colors, ▼/▲ arrow).
        /// Godot draws the selection with a TextLine at x 16, 20 px, in the width less 64, trimmed with an ellipsis;
        /// the arrow is an 18 px glyph centered in a 24 px box that starts 38 px from the right.</para>
        /// <para>The popup is a PanelContainer (2 px cyan border, radius 4, cyan shadow 10, content margins 8) around a
        /// 340 x 260 ScrollContainer holding a VBox (separation 4) of 320 x 42 option buttons. TMP sizes and moves the
        /// template's root, so the root is the 340 x 260 view itself, 8 px in from the panel, and the panel is drawn by
        /// a child that expands 8 px past it on every side. TMP shrinks the root when the options are shorter than
        /// the view; the panel child keeps its fixed 260 + 16 height from the top, as Godot's panel does. Each option is
        /// a 46 px slot whose style is drawn 4 px short at the bottom (the VBox gap); <see cref="CyberDropdownItem"/>
        /// chooses its normal style. The vertical scrollbar is Godot's default theme bar: 8 px wide, a
        /// (0.1, 0.1, 0.1, 0.6) track and a (1, 1, 1, 0.4) grabber, both fully rounded, at the view's right edge.</para>
        /// <para>The list opens with no fade, as Godot's popup simply becomes visible.</para>
        /// </remarks>
        private static void AddDropdown(RectTransform rect, GodotControlLayout layout)
        {
            const string localeFont = "res://assets/fonts/LocaleSelectorFont.tres";
            var body = rect.gameObject.AddComponent<CyberDropdownBody>();
            var dropdown = rect.gameObject.AddComponent<TMP_Dropdown>();
            dropdown.targetGraphic = body;
            dropdown.transition = Selectable.Transition.None;
            dropdown.alphaFadeSpeed = 0f;
            layout.MinimumSize = Vector2.Max(layout.MinimumSize, new Vector2(320, 52));

            var caption = NewRect("__Caption", rect);
            Stretch(caption, new Vector4(16, 0, 48, 0));
            dropdown.captionText = Text(caption, "", localeFont, 20, new Color(.95f, .98f, 1f), TextAlignmentOptions.MidlineLeft);
            dropdown.captionText.overflowMode = TextOverflowModes.Ellipsis;
            var arrow = NewRect("__Arrow", rect);
            arrow.anchorMin = new Vector2(1, 0);
            arrow.anchorMax = Vector2.one;
            arrow.offsetMin = new Vector2(-38, 0);
            arrow.offsetMax = new Vector2(-14, 0);
            body.Arrow = Text(arrow, "▼", localeFont, 18, new Color(0, .94f, 1f, .9f), TextAlignmentOptions.Midline);

            // The template root is the scroll view; TMP positions it below the body (or above, if it would leave the
            // screen) and the 8 px offsets put the panel's outer edge 6 px from the body, like Godot's posY.
            var template = NewRect("__Options", rect);
            template.anchorMin = template.anchorMax = Vector2.zero;
            template.pivot = new Vector2(0, 1);
            template.sizeDelta = new Vector2(340, CyberDropdownItem.ViewHeight);
            template.anchoredPosition = new Vector2(8, -14);
            var scroll = template.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;

            var panel = NewRect("__Panel", template);
            panel.anchorMin = new Vector2(0, 1);
            panel.anchorMax = Vector2.one;
            panel.pivot = new Vector2(.5f, 1);
            panel.sizeDelta = new Vector2(0, CyberDropdownItem.ViewHeight);
            panel.anchoredPosition = Vector2.zero;
            var frame = panel.gameObject.AddComponent<GodotControlStyle>();
            frame.Normal = new GodotControlStyle.Skin
            {
                Background = new Color(.03f, .06f, .12f, .98f), Stroke = new Color(0, .94f, 1, .9f),
                Border = Vector4.one * 2, Radius = Vector4.one * 4, Expand = Vector4.one * 8,
                Shadow = new Color(0, .94f, 1f, .35f), ShadowSize = 10
            };
            frame.Hover = frame.Pressed = frame.Disabled = frame.Normal;

            var viewport = NewRect("__Viewport", template);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;
            var items = NewRect("__Items", viewport);
            items.anchorMin = new Vector2(0, 1);
            items.anchorMax = Vector2.one;
            items.pivot = new Vector2(.5f, 1);
            items.sizeDelta = new Vector2(0, CyberDropdownItem.Height + CyberDropdownItem.Gap);
            items.anchoredPosition = Vector2.zero;
            scroll.content = items;

            var item = NewRect("__Option", items);
            item.anchorMin = Vector2.zero;
            item.anchorMax = new Vector2(0, 1);
            item.pivot = new Vector2(0, .5f);
            item.sizeDelta = new Vector2(320, 0);
            item.anchoredPosition = Vector2.zero;
            var surface = item.gameObject.AddComponent<GodotControlStyle>();
            var toggle = item.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = surface;
            toggle.transition = Selectable.Transition.None;
            surface.Normal = CyberDropdownItem.Plain;
            surface.Hover = surface.Pressed = new GodotControlStyle.Skin
            {
                Background = new Color(0f, .6f, .9f, .5f), Stroke = new Color(0, .94f, 1, .9f),
                Border = new Vector4(4, 0, 0, 0), Expand = new Vector4(0, 0, 0, -CyberDropdownItem.Gap)
            };
            surface.Focus = surface.Hover;   // Godot uses the hover box as the focus overlay
            surface.Disabled = surface.Normal;
            var option = NewRect("__Caption", item);
            Stretch(option, new Vector4(14, 0, 14, CyberDropdownItem.Gap));
            dropdown.itemText = Text(option, "", localeFont, 20, new Color(.95f, .98f, 1f), TextAlignmentOptions.MidlineLeft);
            surface.Caption = dropdown.itemText;
            // Normal, hover, pressed, disabled and focus font colors: two overrides and Godot's default theme.
            surface.CaptionColors = new[]
            {
                new Color(.95f, .98f, 1f), new Color(0f, 1f, 1f), Color.white,
                new Color(.875f, .875f, .875f, .5f), new Color(.95f, .95f, .95f)
            };
            item.gameObject.AddComponent<CyberDropdownItem>();

            var bar = NewRect("__Scrollbar", template);
            bar.anchorMin = bar.anchorMax = Vector2.one;
            bar.pivot = Vector2.one;
            bar.sizeDelta = new Vector2(8, CyberDropdownItem.ViewHeight);
            bar.anchoredPosition = Vector2.zero;
            var track = bar.gameObject.AddComponent<GodotControlStyle>();
            track.Normal = new GodotControlStyle.Skin { Background = new Color(.1f, .1f, .1f, .6f), Radius = Vector4.one * 4 };
            track.Hover = track.Pressed = track.Disabled = track.Normal;
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.transition = Selectable.Transition.None;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scrollbar.targetGraphic = track;
            var area = NewRect("__Sliding", bar);
            Stretch(area);
            var handle = NewRect("__Grabber", area);
            Stretch(handle);
            var grabber = handle.gameObject.AddComponent<GodotControlStyle>();
            grabber.Normal = new GodotControlStyle.Skin { Background = new Color(1, 1, 1, .4f), Radius = Vector4.one * 4 };
            grabber.Hover = grabber.Pressed = grabber.Disabled = grabber.Normal;
            grabber.raycastTarget = false;
            scrollbar.handleRect = handle;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            dropdown.template = template;
            template.gameObject.SetActive(false);
        }

        /// <summary>Maps Godot Range values to sliders, excluding ProgressBar from input navigation.</summary>
        private static void AddSlider(RectTransform rect, string type, Dictionary<string, string> values,
            GodotControlDocument document, GodotControlDocument theme, GodotControlLayout layout)
        {
            bool progress = type == "ProgressBar";
            var background = rect.gameObject.AddComponent<GodotControlStyle>();
            background.Normal = ReadStyle(type, "background", values, document, theme, DefaultPanel);
            background.Hover = background.Pressed = background.Disabled = background.Normal;
            background.raycastTarget = !progress;
            var fill = NewRect("__Fill", rect);
            Stretch(fill);
            var fillStyle = fill.gameObject.AddComponent<GodotControlStyle>();
            fillStyle.Normal = ReadStyle(type, "fill", values, document, theme,
                new GodotControlStyle.Skin { Background = new Color(0, .94f, 1), Radius = Vector4.one * 4 });
            fillStyle.raycastTarget = false;
            var slider = rect.gameObject.AddComponent<GodotControlSlider>();
            slider.targetGraphic = background;
            slider.transition = Selectable.Transition.None;
            slider.fillRect = fill;
            slider.minValue = Number(values, "min_value");
            slider.maxValue = Number(values, "max_value", 100);
            slider.Step = Number(values, "step", progress ? 1 : .01f);
            layout.MinimumSize.y = Mathf.Max(layout.MinimumSize.y, progress ? 12 : 16);
            if (progress)
            {
                slider.navigation = new Navigation { mode = Navigation.Mode.None };
                slider.interactable = false;
                if (values.GetValueOrDefault("show_percentage") != "false")
                {
                    var caption = NewRect("__Percentage", rect);
                    Stretch(caption);
                    slider.PercentageLabel = Text(caption, "0%", DefaultFont, 16, Color.white, TextAlignmentOptions.Center);
                }
            }
            else
            {
                var handle = NewRect("__Handle", rect);
                handle.anchorMin = new Vector2(0, .5f);
                handle.anchorMax = handle.anchorMin;
                handle.pivot = new Vector2(.5f, .5f);
                handle.sizeDelta = new Vector2(16, 16);
                handle.gameObject.AddComponent<Image>().color = new Color(.95f, .95f, .95f);
                slider.handleRect = handle;
            }
            slider.SetValueWithoutNotify(Number(values, "value"));
        }

        /// <summary>Resolves StyleBoxFlat fields from a node override or its inherited theme.</summary>
        private static GodotControlStyle.Skin ReadStyle(string type, string key, Dictionary<string, string> values,
            GodotControlDocument document, GodotControlDocument theme, GodotControlStyle.Skin fallback)
        {
            var style = document.Local(values.GetValueOrDefault($"theme_override_styles/{key}", ""));
            if (style == null && theme != null)
                style = theme.Local(theme.Properties.GetValueOrDefault($"{type}/styles/{key}", ""));
            if (style == null) return fallback;
            var props = style.Values;
            var border = Edges(props, "border_width_");
            var insets = Edges(props, "content_margin_", -1);
            for (int i = 0; i < 4; i++) if (insets[i] < 0) insets[i] = border[i];
            return new GodotControlStyle.Skin
            {
                Background = props.GetValueOrDefault("draw_center") == "false" ? Color.clear : Tint(props, "bg_color", new Color(.6f, .6f, .6f)),
                Insets = insets,
                Border = border,
                Expand = Edges(props, "expand_margin_"),
                Radius = new Vector4(Number(props, "corner_radius_top_left"), Number(props, "corner_radius_top_right"),
                    Number(props, "corner_radius_bottom_right"), Number(props, "corner_radius_bottom_left")),
                Stroke = Tint(props, "border_color", new Color(.8f, .8f, .8f)),
                Shadow = Tint(props, "shadow_color", Color.clear),
                ShadowSize = Number(props, "shadow_size")
            };
        }

        /// <summary>Reads left, top, right and bottom values in Godot resource order.</summary>
        private static Vector4 Edges(Dictionary<string, string> values, string prefix, float fallback = 0) =>
            new(Number(values, prefix + "left", fallback), Number(values, prefix + "top", fallback),
                Number(values, prefix + "right", fallback), Number(values, prefix + "bottom", fallback));

        /// <summary>Converts Godot-order edges into uGUI's left, right, top, and bottom order.</summary>
        private static RectOffset Padding(Vector4 edges) => new((int)edges.x, (int)edges.z, (int)edges.y, (int)edges.w);

        /// <summary>Reads a serialized integer or float-encoded numeric constant.</summary>
        private static int Int(Dictionary<string, string> values, string key, int fallback = 0) =>
            (int)Number(values, key, fallback);

        /// <summary>Looks up a theme constant, giving the node override precedence.</summary>
        private static int Constant(string type, string key, Dictionary<string, string> values, GodotControlDocument theme, int fallback) =>
            Int(values, $"theme_override_constants/{key}", theme == null ? fallback : Int(theme.Properties, $"{type}/constants/{key}", fallback));

        /// <summary>Looks up a theme color, giving the node override precedence.</summary>
        private static Color ThemeColor(string type, string key, Dictionary<string, string> values, GodotControlDocument theme, Color fallback) =>
            Tint(values, $"theme_override_colors/{key}", theme == null ? fallback : Tint(theme.Properties, $"{type}/colors/{key}", fallback));

        /// <summary>Loads a scene's authored texture through the shared Godot resource path mapping.</summary>
        private static Texture2D LoadTexture(Dictionary<string, string> values, GodotControlDocument document) =>
            GodotRes.Load<Texture2D>(document.PathOf(values.GetValueOrDefault("texture", "")));
    }
}
