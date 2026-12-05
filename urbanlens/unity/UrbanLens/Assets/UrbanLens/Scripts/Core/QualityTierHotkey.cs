using UnityEngine;

namespace UrbanLens.Core
{
    /// <summary>Keyboard toggle for the quality tier (F9). Lives on the manager object.</summary>
    public class QualityTierHotkey : MonoBehaviour
    {
        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame)
            {
                QualityTier.Toggle();
                Debug.Log("[UrbanLens] Quality tier: " + QualityTier.Current);
            }
        }
    }
}
