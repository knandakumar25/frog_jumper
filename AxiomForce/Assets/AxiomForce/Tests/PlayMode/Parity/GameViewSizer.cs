#nullable enable
using System;
using System.Reflection;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Sets the Editor's Game view to a fixed resolution, by reflection (the Game view API is internal), so a screen grab
    /// from a PlayMode test comes out at the size of the Godot goldens. Does nothing outside the Editor.
    /// </summary>
    public static class GameViewSizer
    {
        /// <summary>Adds (once) and selects a fixed-resolution Game view size; returns false if the internals changed.</summary>
        public static bool Set(int width, int height)
        {
#if UNITY_EDITOR
            try
            {
                Assembly editor = typeof(UnityEditor.Editor).Assembly;
                Type gameView = editor.GetType("UnityEditor.GameView")!;
                Type sizesType = editor.GetType("UnityEditor.GameViewSizes")!;
                Type sizeType = editor.GetType("UnityEditor.GameViewSize")!;
                Type sizeKind = editor.GetType("UnityEditor.GameViewSizeType")!;
                Type singleton = editor.GetType("UnityEditor.ScriptableSingleton`1")!.MakeGenericType(sizesType);
                object sizes = singleton.GetProperty("instance", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
                object group = sizesType.GetMethod("GetGroup")!.Invoke(sizes, new object[] { 0 })!;   // 0 = standalone
                Type groupType = group.GetType();
                string label = $"Parity {width}x{height}";
                int count = (int)groupType.GetMethod("GetTotalCount")!.Invoke(group, null)!;
                int index = -1;
                var getSize = groupType.GetMethod("GetGameViewSize")!;
                for (int i = 0; i < count; i++)
                {
                    object s = getSize.Invoke(group, new object[] { i })!;
                    if ((string)sizeType.GetProperty("baseText")!.GetValue(s)! == label) { index = i; break; }
                }
                if (index < 0)
                {
                    object fixedKind = Enum.ToObject(sizeKind, 1);   // FixedResolution
                    object size = Activator.CreateInstance(sizeType, fixedKind, width, height, label)!;
                    groupType.GetMethod("AddCustomSize")!.Invoke(group, new[] { size });
                    index = count;
                }
                var window = UnityEditor.EditorWindow.GetWindow(gameView);
                gameView.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
                    .Invoke(window, new object?[] { index, null });
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("GameViewSizer: " + e.Message);
                return false;
            }
#else
            return false;
#endif
        }
    }
}
