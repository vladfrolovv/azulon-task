using TMPro;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>Materials, colours and feel numbers of the packing view, kept in one asset so they can be tuned without code.</summary>
    [CreateAssetMenu(menuName = "Azulon Task/Packing Look", fileName = "PackingLook")]
    public sealed class PackingLook : ScriptableObject
    {
        [Header("Materials")]
        [Tooltip("AzulonTask/Packing/Ghost: the see-through landing preview.")]
        public Material Ghost;
        [Tooltip("AzulonTask/Packing/Rim: additive glow on hover.")]
        public Material Rim;
        [Tooltip("AzulonTask/Packing/Soft, Line shape, additive: grid lines and footprint edges.")]
        public Material GridLine;
        [Tooltip("AzulonTask/Packing/Soft, Fill shape: footprint cells.")]
        public Material CellFill;
        [Tooltip("AzulonTask/Packing/Soft, Blob shape: ground marker under a held item.")]
        public Material Shadow;
        [Tooltip("AzulonTask/Packing/Soft, Blob shape, drawn over everything: the pill behind labels.")]
        public Material LabelBackdrop;
        [Tooltip("AzulonTask/Packing/Soft, Blob shape, for particles: landing dust.")]
        public Material Dust;
        [Tooltip("AzulonTask/Packing/Outline: the edge around items that can be picked up.")]
        public Shader Outline;

        [Header("Label")]
        [Tooltip("The UI theme's body font.")]
        public TMP_FontAsset LabelFont;
        [Tooltip("The pill behind a refusal reason: the UI theme's red.")]
        public Color Refusal = new(0.91f, 0.263f, 0.31f, 1f);

        [Header("Colours")]
        public Color Valid = new(0.35f, 1f, 0.55f, 1f);
        public Color Invalid = new(1f, 0.32f, 0.3f, 1f);
        public Color Hover = new(1f, 0.85f, 0.35f, 1f);
        [Tooltip("Hover glow on a van item that can't be lifted because something rests on it.")]
        public Color Blocked = new(1f, 0.45f, 0.3f, 1f);
        public Color Grid = new(0.45f, 0.85f, 1f, 0.5f);
        [Tooltip("Outline of pile items that can be picked up (alpha-blended, so it shows on a bright sidewalk).")]
        public Color Pickable = new(1f, 0.6f, 0.15f, 0.85f);
        [Tooltip("Free van cells on the floor (alpha-blended).")]
        public Color FreeCell = new(0.8f, 0.96f, 1f, 0.3f);

        [Header("Feel")]
        [Tooltip("How far above the top of the cargo box a held item floats.")]
        public float CarryHeight = 0.35f;
        [Tooltip("Over the van, how far above the cargo box a held item hangs, right over its landing cells.")]
        public float HangHeight = 0.18f;
        [Tooltip("How quickly a held item catches up with the pointer (seconds).")]
        public float FollowTime = 0.07f;
        [Tooltip("Most a moving item leans, in degrees.")]
        public float MaxTilt = 22f;
        [Tooltip("Lean in degrees per unit of speed.")]
        public float TiltPerSpeed = 5f;
        [Tooltip("How high a hovered item lifts.")]
        public float HoverLift = 0.1f;
        [Tooltip("Outline width in pixels (at 1080p) of an item that can be picked up.")]
        public float PickableOutlineWidth = 2.2f;
        [Tooltip("Outline width in pixels (at 1080p) of the hovered item.")]
        public float HoverOutlineWidth = 4.5f;
        [Tooltip("Seconds for a dropped item to fly into its spot.")]
        public float FlyTime = 0.18f;
        public float SquashAmount = 0.22f;
        public float NudgeStrength = 0.6f;
    }
}
