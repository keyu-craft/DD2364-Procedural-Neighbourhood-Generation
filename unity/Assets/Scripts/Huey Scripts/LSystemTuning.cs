using UnityEngine;

namespace NeighbourhoodStudio
{
    // Inspector controls for the L-system, for testing.
    // Add this component to any GameObject in the scene, change the values, then press Generate.
    // Without it in the scene, LSystem uses its own default values.
    public sealed class LSystemTuning : MonoBehaviour
    {
        [Tooltip("Most degrees a road may turn after each step. 0 = straight grid, 20 = organic.")]
        [Range(0, 45)] public int curviness = 20;

        [Tooltip("How far one collector or side street can grow, in metres.")]
        [Range(20f, 300f)] public float reach = 140f;

        [Tooltip("Chance that a collector also sends a side street backwards.")]
        [Range(0f, 1f)] public float extraSideStreets = 0.3f;

        [Tooltip("How much each step's length may vary. 0 = every step exactly the same.")]
        [Range(0f, 0.5f)] public float irregularity = 0.2f;

        internal static LSystemTuning Active { get; private set; }

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }
    }
}
