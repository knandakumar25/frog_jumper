using TMPro;
using UnityEditor;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>Rebuilds the two Phase 7 uGUI overlays and their reusable action button.</summary>
    public static class Phase7Prefabs
    {
        private const string Directory = "Assets/AxiomForce/Resources/Phase7";

        /// <summary>Saves the prefab resources consumed by Boot and gameplay scene owners.</summary>
        public static void Create()
        {
            if (!AssetDatabase.IsValidFolder(Directory))
                AssetDatabase.CreateFolder("Assets/AxiomForce/Resources", "Phase7");
            var button = CreateButton();
            CreateTouch(button);
            CreateBanner();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Builds the shared touch-button geometry and label.</summary>
        private static TouchButtonView CreateButton()
        {
            var root = new GameObject("TouchButton", typeof(RectTransform));
            Graphic(root, GoHudGraphic.Shape.ActionButton);
            var view = root.AddComponent<TouchButtonView>();
            var label = Text("Caption", root.transform, "", 22, GoHudGraphic.Cyan);
            label.alignment = TextAlignmentOptions.Center;
            Stretch(label.rectTransform);
            Assign(view, "_label", label);
            return Save(root).GetComponent<TouchButtonView>();
        }

        /// <summary>Builds the layer-20 touch surface with its code-drawn joystick and button template.</summary>
        private static void CreateTouch(TouchButtonView button)
        {
            var root = Overlay("TouchControls", 20);
            var touch = root.AddComponent<TouchControls>();
            var surface = RectNode("Surface", root.transform);
            Stretch(surface);
            surface.gameObject.SetActive(false);
            var joystick = Graphic(RectNode("Joystick", surface).gameObject, GoHudGraphic.Shape.Joystick);
            Assign(touch, "_surface", surface);
            Assign(touch, "_joystick", joystick);
            Assign(touch, "_buttonPrefab", button);
            Save(root);
        }

        /// <summary>Builds the layer-90 prompt banner with its accent panel, system label and inline content root.</summary>
        private static void CreateBanner()
        {
            var root = Overlay("PromptBanner", 90);
            var banner = root.AddComponent<PromptBanner>();
            var panel = RectNode("Cut panel", root.transform);
            Graphic(panel.gameObject, GoHudGraphic.Shape.Panel);
            var tag = Text("System label", panel, "◆ AXIOM-OS v4.7", 12, new Color(1, .15f, .58f, .92f));
            tag.alignment = TextAlignmentOptions.MidlineLeft;
            var runs = RectNode("Inline prompts", panel);
            Assign(banner, "_panel", panel);
            Assign(banner, "_tag", tag);
            Assign(banner, "_runs", runs);
            Save(root);
        }

        /// <summary>Creates an independently ordered overlay canvas in the normal player render path.</summary>
        private static GameObject Overlay(string name, int order)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            return root;
        }

        /// <summary>Adds a rectangle under the given parent without preserving its previous world transform.</summary>
        private static RectTransform RectNode(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Creates a non-interactive text element that uses the imported Orbitron font initially.</summary>
        private static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color)
        {
            var label = RectNode(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = AssetPaths.LoadTmpFont("app://assets/fonts/Orbitron-VariableFont.ttf");
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.richText = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Adds a non-interactive reference drawing component.</summary>
        private static GoHudGraphic Graphic(GameObject node, GoHudGraphic.Shape shape)
        {
            var graphic = node.AddComponent<GoHudGraphic>();
            graphic.Widget = shape;
            graphic.raycastTarget = false;
            return graphic;
        }

        /// <summary>Stretches a child across its parent.</summary>
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Assigns a prefab field using Unity's serialized object format.</summary>
        private static void Assign(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Saves a prefab while preserving the existing asset's GUID, then removes the temporary scene object.</summary>
        private static GameObject Save(GameObject root)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Directory}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
