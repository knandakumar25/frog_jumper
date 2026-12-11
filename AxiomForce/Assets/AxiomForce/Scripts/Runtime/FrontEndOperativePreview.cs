#nullable enable
using UnityEngine;
using UnityEngine.UI;
using static AxiomForce.FrontEndSelectors;

namespace AxiomForce
{
    /// <summary>Plays the shipped SpriteCook animation slices in the selection dossier's fixed-baseline preview.</summary>
    internal sealed class FrontEndOperativePreview : MonoBehaviour
    {
        private RectTransform _stage = null!;
        private Image _sprite = null!;
        private FrontEndPreviewArc _arc = null!;
        private string _id = "";
        private SpriteFramesData? _frames;
        private string _action = "Idle";
        private int _ability = -1;
        private float _elapsed;

        /// <summary>Creates the preview floor, sprite and ability effects under the authored dossier layout.</summary>
        internal void Build()
        {
            _stage = (RectTransform)transform;
            var background = gameObject.AddComponent<Image>();
            background.color = new Color32(16, 27, 44, 255);
            background.raycastTarget = false;

            var floor = new GameObject("Floor", typeof(RectTransform)).AddComponent<Image>();
            floor.transform.SetParent(transform, false);
            TopRect(floor.rectTransform, Vector2.zero, Vector2.right, new Vector2(12, 27), new Vector2(-12, 29));
            floor.color = new Color(.10f, .36f, .40f);
            floor.raycastTarget = false;

            _sprite = new GameObject("Operative", typeof(RectTransform)).AddComponent<Image>();
            _sprite.transform.SetParent(transform, false);
            _sprite.raycastTarget = false;
            _arc = new GameObject("AbilityArc", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<FrontEndPreviewArc>();
            _arc.transform.SetParent(transform, false);
            TopRect(_arc.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _arc.raycastTarget = false;
        }

        /// <summary>Selects a body by stable asset ID and returns to its idle motion.</summary>
        internal void Select(string id)
        {
            if (_id != id)
            {
                _id = id;
                _frames = AssetPaths.Load<SpriteFramesData>($"app://assets/characters/rendered/{id}.frames");
            }
            Play("Idle");
        }

        /// <summary>Restarts a movement or one of the four tactical ability slots at its first frame.</summary>
        internal void Play(string action, int ability = -1)
        {
            _action = action;
            _ability = ability;
            _elapsed = 0;
            Draw();
        }

        /// <summary>Advances the preview in unscaled time and returns one-shot actions to idle.</summary>
        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed > 1.6f && _action is not ("Idle" or "Walk" or "Run")) Play("Idle");
            else Draw();
        }

        /// <summary>Positions the current frame at the reference foot baseline and applies the action's visual travel.</summary>
        internal void Draw()
        {
            string motion = _id == "cyber_shogun" ? _action : _ability switch
            {
                0 => "Katana", 1 => "Kinetic Parry", 2 => "Cyber Dash", 3 => "Ground Slam", _ => _action
            };
            string animation = motion switch
            {
                "Walk" or "Run" => "running",
                "Jump" or "Double jump" => "jumping",
                "Katana" or "Kinetic Parry" => "sword_attack",
                "Martial strike" => "karate_attack",
                "Shogun's Flash" or "Cyber Dash" => "blade_dash",
                "Ground Slam" => _elapsed < .6f ? "jumping" : "karate_attack",
                _ => "idle"
            };
            var frames = _frames != null ? _frames.Find(animation)?.frames : null;
            _sprite.enabled = frames is { Count: > 0 };
            _arc.enabled = false;
            if (frames is not { Count: > 0 }) return;
            float fps = _action == "Walk" ? 6 : _action == "Run" ? 12 : 8;
            int frame = (int)(_elapsed * fps);
            frame = _action is "Idle" or "Walk" or "Run" ? frame % frames.Count : Mathf.Min(frame, frames.Count - 1);
            _sprite.sprite = frames[motion == "Kinetic Parry" ? 0 : frame].sprite!;

            float width = _stage.rect.width;
            float side = Mathf.Min(width * .70f, Mathf.Min(410, _stage.rect.height * .85f));
            float t = Mathf.Clamp01(_elapsed / 1.2f);
            float lift = _action is "Jump" or "Double jump" ? Mathf.Sin(t * Mathf.PI) * 90 : 0;
            if (_action == "Double jump") lift += Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2)) * 35;
            if (motion == "Ground Slam" && _elapsed < .6f) lift = Mathf.Sin(_elapsed / .6f * Mathf.PI) * 90;
            float offset = motion is "Shogun's Flash" or "Cyber Dash"
                ? (Mathf.Clamp01(_elapsed * 3) - .5f) * width * .35f : 0;
            TopRect(_sprite.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(offset - side / 2, 28 + lift - side * .125f),
                new Vector2(offset + side / 2, 28 + lift + side * .875f));

            var origin = _stage.rect.min + new Vector2(width / 2, 28);
            if (motion == "Kinetic Parry") _arc.Draw(origin + new Vector2(side * .12f, side * .38f), side * .26f, -90, 90, 4, 1);
            if (motion == "Ground Slam" && _elapsed >= .6f && _elapsed < 1.5f)
                _arc.Draw(origin + new Vector2(0, 5), 20 + (_elapsed - .6f) * 90, 0, 180, 3, 1.5f - _elapsed);
        }
    }
}
