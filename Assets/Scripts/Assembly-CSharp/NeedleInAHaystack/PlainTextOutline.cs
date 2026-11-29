using TMPro;
using UnityEngine;

namespace NeedleInAHaystack
{
    // Retain the serialized component and legacy entry points for older scenes.
    [DisallowMultipleComponent]
    public sealed class PlainTextOutline : MonoBehaviour
    {
        public static void Apply(TMP_Text text) { }
        public static void Apply(TMP_Text text, Color color, float width) { }
        public static void ApplyWidthInUnits(TMP_Text text, Color color, float units) { }
    }
}
