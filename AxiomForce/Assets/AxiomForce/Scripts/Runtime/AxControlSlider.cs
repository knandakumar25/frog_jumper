using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Preserves an original HSlider's authored value step during pointer and navigation input.</summary>
    public sealed class AxControlSlider : Slider
    {
        /// <summary>The amount moved by one input step in the original Range coordinates.</summary>
        public float Step;
        /// <summary>Optional ProgressBar caption, refreshed from the normalized range value.</summary>
        public TMP_Text PercentageLabel;

        /// <summary>Snaps the new value before storing it or invoking listeners.</summary>
        protected override void Set(float input, bool sendCallback = true)
        {
            if (Step > 0) input = minValue + Mathf.Floor((input - minValue) / Step + .5f) * Step;
            base.Set(input, sendCallback);
            if (PercentageLabel != null)
                PercentageLabel.text = $"{Mathf.RoundToInt(normalizedValue * 100)}%";
        }

        /// <summary>Moves one authored step when moving horizontally inside the slider.</summary>
        public override void OnMove(AxisEventData data)
        {
            if (Step > 0 && IsInteractable() && IsActive())
            {
                if (data.moveDir == MoveDirection.Left && FindSelectableOnLeft() == null)
                {
                    value -= Step;
                    return;
                }
                if (data.moveDir == MoveDirection.Right && FindSelectableOnRight() == null)
                {
                    value += Step;
                    return;
                }
            }
            base.OnMove(data);
        }
    }
}
