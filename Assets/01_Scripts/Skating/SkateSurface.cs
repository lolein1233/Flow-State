using UnityEngine;

namespace Flowstate.Skating
{
    [DisallowMultipleComponent]
    public sealed class SkateSurface : MonoBehaviour
    {
        [Tooltip("Use the alternate steering and slope family observed in the reference.")]
        public bool alternateResponse = true;
        [Range(0f, 2f)] public float wheelAudioLevel = 1.15f;
        [Tooltip("Multiplier on free rolling losses. 1 is the default concrete surface.")]
        [Range(0.1f, 3f)] public float rollingResistance = 1f;
    }
}
